using System.Security.Cryptography;
using System.Text.Json;
using Clloxy.Database;
using Clloxy.Database.Models;
using Clloxy.Database.Repositories;
using Clloxy.Models;
using Clloxy.Services.Abstractions;
using SQLite;

namespace Clloxy.Services
{
    /// <summary>
    /// Orchestrates the full E2EE message flow:
    /// 1. Ensure Signal session exists (X3DH on first message to new contact)
    /// 2. Encrypt with Double Ratchet / Sender Keys
    /// 3. Send ciphertext to server (or queue in outbox on failure)
    /// 4. Re-encrypt plaintext with local AES-GCM key for local storage
    /// 5. Save LocalMessage to SQLCipher DB
    /// Plaintext is NEVER stored unencrypted locally or server-side.
    /// </summary>
    public class MessagingService
    {
        private readonly WebSocketService _wsService;
        private readonly MessageRepository _messageRepo;
        private readonly LocalDatabase _localDb;
        private readonly ISecureStorageService _secureStorage;
        private readonly IAuthService _authService;
        private readonly SignalProtocolService _signalService;
        private readonly IApiClient _apiClient;

        // Local storage encryption key (AES-256, from SecureStorage)
        private byte[]? _localEncryptionKey;

        public event Action<ChatMessage>? MessageReceived;
        public event Action<string>? MessageDeletedForEveryone;  // messageId

        public MessagingService(
            WebSocketService wsService,
            MessageRepository messageRepo,
            LocalDatabase localDb,
            ISecureStorageService secureStorage,
            IAuthService authService,
            SignalProtocolService signalService,
            IApiClient apiClient)
        {
            _wsService = wsService;
            _messageRepo = messageRepo;
            _localDb = localDb;
            _secureStorage = secureStorage;
            _authService = authService;
            _signalService = signalService;
            _apiClient = apiClient;

            _wsService.MessageReceived += OnMessageReceived;
            _wsService.MessageDeleted += OnMessageDeleted;
            _wsService.ConnectionStatusChanged += OnConnectionStatusChanged;
            _wsService.PreKeysLow += OnPreKeysLow;
        }

        public async Task InitializeAsync()
        {
            _localEncryptionKey = await GetOrCreateLocalEncryptionKeyAsync();
            await _wsService.ConnectAsync();
        }

        private void OnConnectionStatusChanged(bool isConnected)
        {
            if (isConnected)
                Task.Run(ProcessOutboxAsync);
        }

        private void OnMessageDeleted(string messageId, string deletedBy)
        {
            MainThread.BeginInvokeOnMainThread(() => MessageDeletedForEveryone?.Invoke(messageId));
        }

        // Phase O: Offline queue processing
        private async Task ProcessOutboxAsync()
        {
            try
            {
                var db = await _localDb.GetConnectionAsync();
                var pending = await db.Table<OutboxMessage>()
                    .Where(m => m.RetryCount < 5)
                    .OrderBy(m => m.CreatedAt)
                    .ToListAsync();

                foreach (var item in pending)
                {
                    try
                    {
                        if (item.GroupId != null)
                        {
                            await _wsService.SendGroupMessageAsync(
                                item.GroupId, item.CiphertextBase64, item.ReplyToMessageId);
                        }
                        else
                        {
                            var deviceId = _authService.CurrentDeviceId ?? "";
                            await _wsService.SendMessageAsync(
                                item.RecipientId, deviceId, "", item.CiphertextBase64, item.ContentType);
                        }
                        await db.DeleteAsync(item);
                    }
                    catch
                    {
                        item.RetryCount++;
                        await db.UpdateAsync(item);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Outbox] Process error: {ex.Message}");
            }
        }

        private async Task QueueInOutboxAsync(
            string recipientId, string ciphertextBase64, string contentType,
            string? groupId = null, string? replyToId = null)
        {
            try
            {
                var db = await _localDb.GetConnectionAsync();
                await db.InsertAsync(new OutboxMessage
                {
                    Id = Guid.NewGuid().ToString(),
                    RecipientId = recipientId,
                    CiphertextBase64 = ciphertextBase64,
                    ContentType = contentType,
                    GroupId = groupId,
                    ReplyToMessageId = replyToId,
                    CreatedAt = DateTime.UtcNow,
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Outbox] Enqueue error: {ex.Message}");
            }
        }

        public async Task<ChatMessage> SendTextAsync(
            string recipientId,
            string recipientDeviceId,
            string plaintext,
            string? replyToId = null,
            string? replyToPreview = null,
            string? replyToSender = null)
        {
            var messageId = Guid.NewGuid().ToString();
            var senderId = _authService.CurrentUserId ?? throw new InvalidOperationException("Not authenticated");
            var deviceId = _authService.CurrentDeviceId ?? throw new InvalidOperationException("No device");

            // Step 1: Ensure Double Ratchet session exists (X3DH on first message)
            await EnsureSessionAsync(recipientId);

            // Step 2: Signal-encrypt plaintext with Double Ratchet
            var ciphertextBytes = await _signalService.RatchetEncryptAsync(recipientId, plaintext);
            var ciphertextBase64 = Convert.ToBase64String(ciphertextBytes);

            // Step 3: Send to server (queue in outbox on failure)
            try
            {
                await _wsService.SendMessageAsync(
                    recipientId,
                    deviceId,
                    recipientDeviceId,
                    ciphertextBase64,
                    "WHISPER");
            }
            catch
            {
                await QueueInOutboxAsync(recipientId, ciphertextBase64, "WHISPER");
            }

            // Step 4: Locally re-encrypt plaintext with AES-GCM local key
            var encryptedLocal = EncryptForLocalStorage(System.Text.Encoding.UTF8.GetBytes(plaintext));

            // Step 5: Persist to SQLCipher DB
            var localMsg = new LocalMessage
            {
                Id = messageId,
                ConversationId = recipientId,
                SenderId = senderId,
                IsSentByMe = true,
                EncryptedPlaintext = encryptedLocal,
                Type = "text",
                Status = "sent",
                Timestamp = DateTime.UtcNow,
            };
            await _messageRepo.InsertAsync(localMsg);

            return new ChatMessage
            {
                Id = messageId,
                ConversationId = recipientId,
                SenderId = senderId,
                IsSentByMe = true,
                DecryptedText = plaintext,
                Type = MessageType.Text,
                Status = MessageStatus.Sent,
                Timestamp = DateTime.UtcNow,
                ReplyToId = replyToId,
                ReplyToPreview = replyToPreview,
                ReplyToSender = replyToSender,
            };
        }

        private void OnMessageReceived(string senderId, string messageId, string ciphertextBase64, string msgType)
        {
            Task.Run(async () =>
            {
                try
                {
                    var fullEnvelope = Convert.FromBase64String(ciphertextBase64);
                    if (fullEnvelope.Length < 2)
                        throw new CryptographicException("Envelope too short");

                    // Flag byte: 0x01 = X3DH init message, 0x00 = regular ratchet message
                    byte flag = fullEnvelope[0];
                    byte[] ratchetEnvelope;

                    if (flag == 0x01)
                    {
                        // X3DH header: [0x01] | identityKey(32) | ephemeralKey(32) | opkId(4) | ratchetEnvelope
                        if (fullEnvelope.Length < 1 + 32 + 32 + 4)
                            throw new CryptographicException("Invalid X3DH envelope");
                        var senderIdKey = fullEnvelope[1..33];
                        var senderEphKey = fullEnvelope[33..65];
                        int opkId = BitConverter.ToInt32(fullEnvelope, 65);
                        ratchetEnvelope = fullEnvelope[69..];

                        // Establish receiver-side session if not already present
                        if (!await _signalService.HasSessionAsync(senderId))
                            await _signalService.AcceptX3DHSessionAsync(senderId, senderIdKey, senderEphKey, opkId);
                    }
                    else
                    {
                        ratchetEnvelope = fullEnvelope[1..];
                    }

                    // Signal-decrypt with Double Ratchet
                    var plaintext = await _signalService.RatchetDecryptAsync(senderId, ratchetEnvelope);

                    // Locally re-encrypt for storage
                    var encryptedLocal = EncryptForLocalStorage(System.Text.Encoding.UTF8.GetBytes(plaintext));

                    var localMsg = new LocalMessage
                    {
                        Id = messageId,
                        ConversationId = senderId,
                        SenderId = senderId,
                        IsSentByMe = false,
                        EncryptedPlaintext = encryptedLocal,
                        Type = "text",
                        Status = "delivered",
                        Timestamp = DateTime.UtcNow,
                    };
                    await _messageRepo.InsertAsync(localMsg);

                    MainThread.BeginInvokeOnMainThread(() =>
                        MessageReceived?.Invoke(new ChatMessage
                        {
                            Id = messageId,
                            ConversationId = senderId,
                            SenderId = senderId,
                            IsSentByMe = false,
                            DecryptedText = plaintext,
                            Type = MessageType.Text,
                            Status = MessageStatus.Delivered,
                            Timestamp = DateTime.UtcNow,
                        }));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Messaging] Decrypt failed: {ex.Message}");
                }
            });
        }

        private byte[] EncryptForLocalStorage(byte[] plaintext)
        {
            if (_localEncryptionKey == null) throw new InvalidOperationException("Encryption key not loaded");
            var nonce = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16];
            using var aes = new AesGcm(_localEncryptionKey, 16);
            aes.Encrypt(nonce, plaintext, ciphertext, tag);
            return [..nonce, ..ciphertext, ..tag];
        }

        public byte[] DecryptFromLocalStorage(byte[] encryptedBytes)
        {
            if (_localEncryptionKey == null) throw new InvalidOperationException("Encryption key not loaded");
            var nonce = encryptedBytes[..12];
            var tag = encryptedBytes[^16..];
            var ciphertext = encryptedBytes[12..^16];
            var plaintext = new byte[ciphertext.Length];
            using var aes = new AesGcm(_localEncryptionKey, 16);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }

        private async Task<byte[]> GetOrCreateLocalEncryptionKeyAsync()
        {
            var keyB64 = await _secureStorage.GetAsync("local.encryption_key");
            if (!string.IsNullOrEmpty(keyB64))
                return Convert.FromBase64String(keyB64);

            var key = RandomNumberGenerator.GetBytes(32);
            await _secureStorage.SetAsync("local.encryption_key", Convert.ToBase64String(key));
            return key;
        }

        /// <summary>
        /// Ensures a Double Ratchet session exists for the given peer.
        /// If not, fetches their pre-key bundle and runs X3DH key agreement.
        /// </summary>
        private async Task EnsureSessionAsync(string peerId)
        {
            if (await _signalService.HasSessionAsync(peerId)) return;

            var bundle = await _apiClient.GetDataAsync<PreKeyBundleDto>($"/api/devices/{peerId}/prekey-bundle");
            if (bundle == null)
                throw new InvalidOperationException($"Could not fetch pre-key bundle for {peerId}");

            await _signalService.InitiateX3DHSessionAsync(peerId, new PreKeyBundle
            {
                UserId = peerId,
                DeviceId = bundle.DeviceId ?? "",
                IdentityKey = Convert.FromBase64String(bundle.IdentityKey),
                // Backend returns signedPreKey as a nested object: { keyId, publicKey, signature }
                SignedPreKey = Convert.FromBase64String(bundle.SignedPreKey?.PublicKey ?? ""),
                SignedPreKeySignature = Convert.FromBase64String(bundle.SignedPreKey?.Signature ?? ""),
                OneTimePreKey = bundle.OneTimePreKey != null
                    ? Convert.FromBase64String(bundle.OneTimePreKey.PublicKey)
                    : null,
                OneTimePreKeyId = bundle.OneTimePreKey?.KeyId,
            });
        }

        /// <summary>Auto-replenish one-time pre-keys when the server signals they are running low.</summary>
        private void OnPreKeysLow(int remaining)
        {
            Task.Run(async () =>
            {
                try
                {
                    var newKeys = await _signalService.GenerateOneTimePreKeysAsync(100);
                    var payload = newKeys.Select(k => new
                    {
                        keyId = k.KeyId,
                        publicKey = Convert.ToBase64String(k.PublicKey),
                    }).ToList();
                    await _apiClient.PostVoidAsync("/api/devices/prekeys/replenish", new { keys = payload });
                    System.Diagnostics.Debug.WriteLine($"[Messaging] Replenished {newKeys.Count} pre-keys (had {remaining} remaining)");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Messaging] Pre-key replenishment failed: {ex.Message}");
                }
            });
        }

        // DTOs matching the backend prekey bundle response
        private class PreKeyBundleDto
        {
            public string? DeviceId { get; set; }
            public string IdentityKey { get; set; } = "";
            public SignedPreKeyDto? SignedPreKey { get; set; }
            public OneTimePreKeyDto? OneTimePreKey { get; set; }
        }

        private class SignedPreKeyDto
        {
            public int KeyId { get; set; }
            public string PublicKey { get; set; } = "";
            public string Signature { get; set; } = "";
        }

        private class OneTimePreKeyDto
        {
            public int KeyId { get; set; }
            public string PublicKey { get; set; } = "";
        }
    }
}
