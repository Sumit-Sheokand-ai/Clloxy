using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Clloxy.Services.Abstractions;

namespace Clloxy.Services
{
    /// <summary>
    /// Plain WebSocket client. Connects to ws://host/ws?token=jwt.
    /// Protocol: JSON frames { "type": "event:name", "payload": {...} }
    /// </summary>
    public class WebSocketService : IAsyncDisposable
    {
        private readonly ISecureStorageService _secureStorage;
        private ClientWebSocket? _ws;
        private CancellationTokenSource? _cts;
        private Task? _receiveLoop;
        private bool _disposed;

        // Reconnect state
        private int _reconnectDelay = 2000; // ms, doubles on each failure, max 30s
        private const int MaxReconnectDelay = 30_000;

        public event Action<string, string, string, string>? MessageReceived;   // senderId, msgId, ciphertext, msgType
        public event Action<int>? PreKeysLow;
        public event Action<string, string, string, bool>? IncomingCall;        // callId, callerId, offerJson, videoEnabled
        public event Action<string, string>? CallAnswered;
        public event Action<string, string>? IceCandidate;
        public event Action<string>? CallEnded;
        public event Action<string, string, string, string, string?>? GroupMessageReceived; // groupId, senderId, msgId, ciphertext, replyToId

        // Phase 15 — new WS events
        public event Action<string, string, DateTime>? MessageEdited;           // msgId, newCiphertext, editedAt
        public event Action<string, string, string?, string>? ReactionUpdated;  // msgId, userId, emoji, action
        public event Action<string, string>? MessageDeleted;                    // msgId, deletedBy
        public event Action<string, string>? GroupMemberLeft;                   // groupId, userId
        public event Action<string, string, string>? StatusReactionReceived;    // statusId, reactorId, emoji
        public event Action<string, string, string, bool>? GroupCallIncoming;   // groupId, callId, callerId, isVideo
        public event Action<string, double, double>? LiveLocationUpdate;        // locationId, lat, lng
        public event Action<string, string, string>? ChannelPostReceived;       // channelId, postId, ciphertext
        public event Action<string, string?, string>? TypingUpdate;             // userId, groupId (null=direct), status
        public event Action<bool>? ConnectionStatusChanged;                     // isConnected

        public bool IsConnected => _ws?.State == WebSocketState.Open;

        // Heartbeat
        private IDispatcherTimer? _pingTimer;
        private DateTime _lastPong = DateTime.UtcNow;
        private const int PingIntervalSeconds = 25;
        private const int PongTimeoutSeconds = 5;

        public WebSocketService(ISecureStorageService secureStorage)
        {
            _secureStorage = secureStorage;
        }

        public async Task ConnectAsync()
        {
            var token = await _secureStorage.GetAsync(Constants.AccessTokenKey);
            if (string.IsNullOrEmpty(token)) return;

            await ConnectInternalAsync(token);

            // Start background receive loop
            _cts = new CancellationTokenSource();
            _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token));
        }

        private async Task ConnectInternalAsync(string token)
        {
            _ws?.Dispose();
            _ws = new ClientWebSocket();

            var wsUri = new Uri($"{Constants.WsBaseUrl}/ws?token={Uri.EscapeDataString(token)}");
            try
            {
                await _ws.ConnectAsync(wsUri, CancellationToken.None);
                _reconnectDelay = 2000; // reset on success
                _lastPong = DateTime.UtcNow;
                System.Diagnostics.Debug.WriteLine("[WS] Connected");
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    ConnectionStatusChanged?.Invoke(true);
                    StartHeartbeat();
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WS] Connect failed: {ex.Message}");
                MainThread.BeginInvokeOnMainThread(() => ConnectionStatusChanged?.Invoke(false));
            }
        }

        private void StartHeartbeat()
        {
            _pingTimer?.Stop();
            _pingTimer = Application.Current?.Dispatcher.CreateTimer();
            if (_pingTimer == null) return;
            _pingTimer.Interval = TimeSpan.FromSeconds(PingIntervalSeconds);
            _pingTimer.Tick += async (_, _) =>
            {
                if (!IsConnected) return;
                try
                {
                    await SendAsync("ping", new { });
                    await Task.Delay(TimeSpan.FromSeconds(PongTimeoutSeconds));
                    if (DateTime.UtcNow - _lastPong > TimeSpan.FromSeconds(PingIntervalSeconds + PongTimeoutSeconds))
                    {
                        System.Diagnostics.Debug.WriteLine("[WS] Pong timeout — reconnecting");
                        _ws?.Abort();
                    }
                }
                catch { }
            };
            _pingTimer.Start();
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[32 * 1024];

            while (!ct.IsCancellationRequested)
            {
                if (_ws?.State != WebSocketState.Open)
                {
                    // Try to reconnect
                    MainThread.BeginInvokeOnMainThread(() => ConnectionStatusChanged?.Invoke(false));
                    await Task.Delay(_reconnectDelay, ct).ConfigureAwait(false);
                    _reconnectDelay = Math.Min(_reconnectDelay * 2, MaxReconnectDelay);

                    var token = await _secureStorage.GetAsync(Constants.AccessTokenKey);
                    if (!string.IsNullOrEmpty(token))
                        await ConnectInternalAsync(token);
                    continue;
                }

                try
                {
                    var sb = new StringBuilder();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", ct);
                            break;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    } while (!result.EndOfMessage);

                    var raw = sb.ToString();
                    if (!string.IsNullOrEmpty(raw))
                        HandleFrame(raw);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[WS] Receive error: {ex.Message}");
                    await Task.Delay(2000, ct).ConfigureAwait(false);
                }
            }
        }

        private void HandleFrame(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var type = doc.RootElement.GetProperty("type").GetString();
                var payload = doc.RootElement.GetProperty("payload");

                switch (type)
                {
                    case "message:deliver":
                        var msgId = payload.GetProperty("messageId").GetString()!;
                        var senderId = payload.GetProperty("senderId").GetString()!;
                        var cipher = payload.GetProperty("ciphertext").GetString()!;
                        var msgType = payload.GetProperty("messageType").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() =>
                            MessageReceived?.Invoke(senderId, msgId, cipher, msgType));
                        break;

                    case "prekeys:low":
                        var count = payload.GetProperty("count").GetInt32();
                        MainThread.BeginInvokeOnMainThread(() => PreKeysLow?.Invoke(count));
                        break;

                    case "call:incoming":
                        var callId = payload.GetProperty("callId").GetString()!;
                        var callerId = payload.GetProperty("callerId").GetString()!;
                        var offer = payload.GetProperty("offer").ToString();
                        var video = payload.GetProperty("videoEnabled").GetBoolean();
                        MainThread.BeginInvokeOnMainThread(() =>
                            IncomingCall?.Invoke(callId, callerId, offer, video));
                        break;

                    case "call:answered":
                        var acallId = payload.GetProperty("callId").GetString()!;
                        var answer = payload.GetProperty("answer").ToString();
                        MainThread.BeginInvokeOnMainThread(() => CallAnswered?.Invoke(acallId, answer));
                        break;

                    case "call:ice":
                        var icallId = payload.GetProperty("callId").GetString()!;
                        var candidate = payload.GetProperty("candidate").ToString();
                        MainThread.BeginInvokeOnMainThread(() => IceCandidate?.Invoke(icallId, candidate));
                        break;

                    case "call:ended":
                        var ecallId = payload.GetProperty("callId").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => CallEnded?.Invoke(ecallId));
                        break;

                    case "group:message:deliver":
                        var gGroupId = payload.GetProperty("groupId").GetString()!;
                        var gSenderId = payload.GetProperty("senderId").GetString()!;
                        var gMsgId = payload.GetProperty("messageId").GetString()!;
                        var gCipher = payload.GetProperty("ciphertext").GetString()!;
                        var gReplyTo = payload.TryGetProperty("replyToMessageId", out var rprop) ? rprop.GetString() : null;
                        MainThread.BeginInvokeOnMainThread(() =>
                            GroupMessageReceived?.Invoke(gGroupId, gSenderId, gMsgId, gCipher, gReplyTo));
                        break;

                    case "message:edited":
                        var editMsgId = payload.GetProperty("messageId").GetString()!;
                        var editCipher = payload.GetProperty("newCiphertext").GetString()!;
                        var editedAtStr = payload.GetProperty("editedAt").GetString()!;
                        var editedAt = DateTime.Parse(editedAtStr, null, System.Globalization.DateTimeStyles.RoundtripKind);
                        MainThread.BeginInvokeOnMainThread(() => MessageEdited?.Invoke(editMsgId, editCipher, editedAt));
                        break;

                    case "reaction:update":
                        var rxMsgId = payload.GetProperty("messageId").GetString()!;
                        var rxUserId = payload.GetProperty("userId").GetString()!;
                        var rxEmoji = payload.TryGetProperty("emoji", out var emojiProp) ? emojiProp.GetString() : null;
                        var rxAction = payload.GetProperty("action").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => ReactionUpdated?.Invoke(rxMsgId, rxUserId, rxEmoji, rxAction));
                        break;

                    case "message:deleted":
                        var delMsgId = payload.GetProperty("messageId").GetString()!;
                        var delBy = payload.GetProperty("deletedBy").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => MessageDeleted?.Invoke(delMsgId, delBy));
                        break;

                    case "group:member_left":
                        var leftGroupId = payload.GetProperty("groupId").GetString()!;
                        var leftUserId = payload.GetProperty("userId").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => GroupMemberLeft?.Invoke(leftGroupId, leftUserId));
                        break;

                    case "status:reaction":
                        var srStatusId = payload.GetProperty("statusId").GetString()!;
                        var srReactorId = payload.GetProperty("reactorId").GetString()!;
                        var srEmoji = payload.GetProperty("emoji").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => StatusReactionReceived?.Invoke(srStatusId, srReactorId, srEmoji));
                        break;

                    case "group:call:incoming":
                        var gcGroupId = payload.GetProperty("groupId").GetString()!;
                        var gcCallId = payload.GetProperty("callId").GetString()!;
                        var gcCallerId = payload.GetProperty("callerId").GetString()!;
                        var gcIsVideo = payload.TryGetProperty("isVideo", out var gcVidProp) && gcVidProp.GetBoolean();
                        MainThread.BeginInvokeOnMainThread(() => GroupCallIncoming?.Invoke(gcGroupId, gcCallId, gcCallerId, gcIsVideo));
                        break;

                    case "location:update":
                        var locId = payload.GetProperty("locationId").GetString()!;
                        var locLat = payload.GetProperty("lat").GetDouble();
                        var locLng = payload.GetProperty("lng").GetDouble();
                        MainThread.BeginInvokeOnMainThread(() => LiveLocationUpdate?.Invoke(locId, locLat, locLng));
                        break;

                    case "channel:post":
                        var cpChannelId = payload.GetProperty("channelId").GetString()!;
                        var cpPostId = payload.GetProperty("postId").GetString()!;
                        var cpCipher = payload.GetProperty("ciphertext").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => ChannelPostReceived?.Invoke(cpChannelId, cpPostId, cpCipher));
                        break;

                    case "typing:update":
                        var typUserId = payload.GetProperty("userId").GetString()!;
                        var typGroupId = payload.TryGetProperty("groupId", out var tgp) ? tgp.GetString() : null;
                        var typStatus = payload.GetProperty("status").GetString()!;
                        MainThread.BeginInvokeOnMainThread(() => TypingUpdate?.Invoke(typUserId, typGroupId, typStatus));
                        break;

                    case "pong":
                        _lastPong = DateTime.UtcNow;
                        break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WS] Frame parse error: {ex.Message}");
            }
        }

        private async Task SendAsync(string type, object payload)
        {
            if (_ws?.State != WebSocketState.Open)
                throw new InvalidOperationException("WebSocket not connected");

            var frame = JsonSerializer.Serialize(new { type, payload });
            var bytes = Encoding.UTF8.GetBytes(frame);
            await _ws.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                endOfMessage: true,
                CancellationToken.None);
        }

        public Task SendMessageAsync(
            string recipientId,
            string senderDeviceId,
            string recipientDeviceId,
            string ciphertextBase64,
            string messageType) =>
            SendAsync("message:send", new
            {
                recipientId,
                senderDeviceId,
                recipientDeviceId,
                ciphertext = ciphertextBase64,
                messageType,
            });

        public Task SendGroupMessageAsync(
            string groupId,
            string ciphertextBase64,
            string? replyToMessageId = null,
            List<string>? mentions = null) =>
            SendAsync("group:message:send", new
            {
                groupId,
                ciphertext = ciphertextBase64,
                messageType = "WHISPER",
                replyToMessageId,
                mentions,
            });

        public Task InitiateCallAsync(string recipientId, string callId, string offerJson, bool videoEnabled) =>
            SendAsync("call:initiate", new { recipientId, callId, offer = offerJson, videoEnabled });

        public Task AnswerCallAsync(string callId, string answerJson) =>
            SendAsync("call:answer", new { callId, answer = answerJson });

        public Task SendIceCandidateAsync(string callId, string candidateJson) =>
            SendAsync("call:ice", new { callId, candidate = candidateJson });

        public Task EndCallAsync(string callId) =>
            SendAsync("call:end", new { callId });

        /// <summary>Generic typed frame send — used by services like LiveLocationService.</summary>
        public Task SendFrameAsync(string type, object payload) => SendAsync(type, payload);

        public async Task DisconnectAsync()
        {
            _cts?.Cancel();
            if (_ws?.State == WebSocketState.Open)
                await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Client disconnect", CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;
            _cts?.Cancel();
            if (_receiveLoop != null)
            {
                try { await _receiveLoop.ConfigureAwait(false); }
                catch { /* ignore */ }
            }
            _ws?.Dispose();
            _cts?.Dispose();
        }
    }
}
