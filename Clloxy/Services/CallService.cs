using Clloxy.Services.Abstractions;

namespace Clloxy.Services
{
    public enum CallState { Idle, Calling, Ringing, Connected, Ended }

    /// <summary>
    /// Manages call state and LiveKit token acquisition.
    /// Actual media transport runs in a WebView that loads the LiveKit client JS.
    /// </summary>
    public class CallService
    {
        private readonly WebSocketService _wsService;
        private readonly IApiClient _apiClient;

        public event Action<string, string, bool>? IncomingCall; // callId, callerId, videoEnabled
        public event Action<string>? CallConnected;              // callId
        public event Action<string>? CallEnded;                  // callId

        public CallState State { get; private set; } = CallState.Idle;
        public string? ActiveCallId { get; private set; }

        // LiveKit connection params — set after InitiateCallAsync / AnswerCallAsync
        public string? LiveKitToken { get; private set; }
        public string? LiveKitUrl { get; private set; }
        public string? RoomName { get; private set; }

        public bool IsMuted { get; private set; }
        public bool IsCameraEnabled { get; private set; } = true;

        public CallService(WebSocketService wsService, IApiClient apiClient)
        {
            _wsService = wsService;
            _apiClient = apiClient;
            _wsService.IncomingCall += OnIncomingCall;
            _wsService.CallAnswered += OnCallAnswered;
            _wsService.CallEnded += OnCallEnded;
        }

        /// <summary>
        /// Initiates an outgoing call. Sends WebSocket signal then fetches LiveKit token.
        /// After this returns, LiveKitToken/LiveKitUrl/RoomName are populated.
        /// </summary>
        public async Task InitiateCallAsync(string recipientId, bool videoEnabled)
        {
            if (State != CallState.Idle)
                throw new InvalidOperationException("Already in a call");

            ActiveCallId = Guid.NewGuid().ToString();
            State = CallState.Calling;

            // Signal the recipient via WebSocket (offer body unused — LiveKit handles media)
            await _wsService.InitiateCallAsync(recipientId, ActiveCallId, "{}", videoEnabled);

            // Fetch LiveKit access token for this room
            await FetchLiveKitTokenAsync(ActiveCallId);
        }

        /// <summary>
        /// Answers an incoming call. Fetches LiveKit token and notifies callee.
        /// </summary>
        public async Task AnswerCallAsync(string callId)
        {
            ActiveCallId = callId;
            await _wsService.AnswerCallAsync(callId, "{}");
            await FetchLiveKitTokenAsync(callId);
            State = CallState.Connected;
            CallConnected?.Invoke(callId);
        }

        public async Task EndCallAsync()
        {
            if (ActiveCallId == null) return;
            State = CallState.Ended;
            await _wsService.EndCallAsync(ActiveCallId);
            ClearCallState();
        }

        public void SetMuted(bool muted) => IsMuted = muted;
        public void SetCameraEnabled(bool enabled) => IsCameraEnabled = enabled;

        private async Task FetchLiveKitTokenAsync(string callId)
        {
            try
            {
                var resp = await _apiClient.PostDataAsync<LiveKitTokenResponse>(
                    $"/api/calls/{callId}/livekit-token", new { });

                if (resp != null)
                {
                    LiveKitToken = resp.Token;
                    LiveKitUrl = resp.LivekitUrl;
                    RoomName = resp.RoomName;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CallService] LiveKit token fetch failed: {ex.Message}");
            }
        }

        private void OnIncomingCall(string callId, string callerId, string offerJson, bool videoEnabled)
        {
            State = CallState.Ringing;
            IncomingCall?.Invoke(callId, callerId, videoEnabled);
        }

        private void OnCallAnswered(string callId, string answerJson)
        {
            State = CallState.Connected;
            CallConnected?.Invoke(callId);
        }

        private void OnCallEnded(string callId)
        {
            ClearCallState();
            CallEnded?.Invoke(callId);
        }

        private void ClearCallState()
        {
            ActiveCallId = null;
            LiveKitToken = null;
            LiveKitUrl = null;
            RoomName = null;
            IsMuted = false;
            IsCameraEnabled = true;
            State = CallState.Idle;
        }

        private class LiveKitTokenResponse
        {
            public string Token { get; set; } = "";
            public string RoomName { get; set; } = "";
            public string LivekitUrl { get; set; } = "";
        }
    }
}
