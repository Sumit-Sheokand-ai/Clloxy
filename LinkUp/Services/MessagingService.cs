using System.Security.Cryptography;
using LinkUp.Database;
using LinkUp.Database.Models;
using LinkUp.Database.Repositories;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    /// <summary>
    /// Orchestrates the full E2EE message flow:
    /// 1. Encrypt with Signal (session.Encrypt)
    /// 2. Send ciphertext to server
    /// 3. Re-encrypt plaintext with local AES-GCM key for local storage
    /// 4. Save LocalMessage to SQLCipher DB
    /// Plaintext is NEVER stored unencrypted locally or server-side.
    /// </summary>
    public class MessagingService
    {
        private readonly WebSocketService _wsService;
        private readonly MessageRepository _messageRepo;
        private readonly ISecureStorageService _secureStorage;
        private readonly IAuthService _authService;

        // Local storage encryption key (AES-256, from SecureStorage)
        private byte[]? _localEncryptionKey;

        public event Action<ChatMessage>? MessageReceived;

        public MessagingService(
            WebSocketService wsService,
            MessageRepository messageRepo,
            ISecureStorageService secureStorage,
            IAuthService authService)
        {
            _wsService = wsService;
            _messageRepo = messageRepo;
            _secureStorage = secureStorage;
            _authService = authService;

            _wsService.MessageReceived += OnMessageReceived;
        }

        public async Task InitializeAsync()
        {
            _localEncryptionKey = await GetOrCreateLocalEncryptionKeyAsync();
            await _wsService.ConnectAsync();
        }

        public async Task<ChatMessage> SendTextAsync(
            string recipientId,
            string recipientDeviceId,
            string plaintext)
        {
            var messageId = Guid.NewGuid().ToString();
            var senderId = _authService.CurrentUserId ?? throw new InvalidOperationException("Not authenticated");
            var deviceId = _authService.CurrentDeviceId ?? throw new InvalidOperationException("No device");

            // Step 1: Signal-encrypt plaintext (Double Ratchet)
            // In production: use libsignal SessionCipher.Encrypt(plaintext)
            var ciphertextBytes = SimulateSignalEncrypt(plaintext);
            var ciphertextBase64 = Convert.ToBase64String(ciphertextBytes);

            // Step 2: Send to server
            await _wsService.SendMessageAsync(
                recipientId,
                deviceId,
                recipientDeviceId,
                ciphertextBase64,
                "WHISPER");

            // Step 3: Locally re-encrypt plaintext with AES-GCM local key
            var encryptedLocal = EncryptForLocalStorage(System.Text.Encoding.UTF8.GetBytes(plaintext));

            // Step 4: Persist to SQLCipher DB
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
            };
        }

        private void OnMessageReceived(string senderId, string messageId, string ciphertextBase64, string msgType)
        {
            Task.Run(async () =>
            {
                try
                {
                    var ciphertext = Convert.FromBase64String(ciphertextBase64);

                    // Signal-decrypt (Double Ratchet)
                    var plaintext = SimulateSignalDecrypt(ciphertext);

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

        // Placeholders — replace with libsignal SessionCipher calls
        private static byte[] SimulateSignalEncrypt(string plaintext) =>
            System.Text.Encoding.UTF8.GetBytes(plaintext); // REPLACE with actual Signal encrypt

        private static string SimulateSignalDecrypt(byte[] ciphertext) =>
            System.Text.Encoding.UTF8.GetString(ciphertext); // REPLACE with actual Signal decrypt
    }
}
