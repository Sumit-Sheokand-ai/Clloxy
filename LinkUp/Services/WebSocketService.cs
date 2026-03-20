using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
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

        public bool IsConnected => _ws?.State == WebSocketState.Open;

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
                System.Diagnostics.Debug.WriteLine("[WS] Connected");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WS] Connect failed: {ex.Message}");
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[32 * 1024];

            while (!ct.IsCancellationRequested)
            {
                if (_ws?.State != WebSocketState.Open)
                {
                    // Try to reconnect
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

        public Task InitiateCallAsync(string recipientId, string callId, string offerJson, bool videoEnabled) =>
            SendAsync("call:initiate", new { recipientId, callId, offer = offerJson, videoEnabled });

        public Task AnswerCallAsync(string callId, string answerJson) =>
            SendAsync("call:answer", new { callId, answer = answerJson });

        public Task SendIceCandidateAsync(string callId, string candidateJson) =>
            SendAsync("call:ice", new { callId, candidate = candidateJson });

        public Task EndCallAsync(string callId) =>
            SendAsync("call:end", new { callId });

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
