namespace LinkUp.Services
{
    public enum CallState { Idle, Calling, Ringing, Connected, Ended }

    public class CallService
    {
        private readonly WebSocketService _wsService;

        public event Action<string, string, bool>? IncomingCall; // callId, callerId, videoEnabled
        public event Action<string>? CallConnected; // callId
        public event Action<string>? CallEnded; // callId

        public CallState State { get; private set; } = CallState.Idle;
        public string? ActiveCallId { get; private set; }

        public CallService(WebSocketService wsService)
        {
            _wsService = wsService;
            _wsService.IncomingCall += OnIncomingCall;
            _wsService.CallAnswered += OnCallAnswered;
            _wsService.CallEnded += OnCallEnded;
        }

        public async Task InitiateCallAsync(string recipientId, bool videoEnabled)
        {
            if (State != CallState.Idle) throw new InvalidOperationException("Already in a call");

            ActiveCallId = Guid.NewGuid().ToString();
            State = CallState.Calling;

            // In production: create WebRTC PeerConnection, generate offer SDP
            var offerJson = """{"type":"offer","sdp":"placeholder_offer"}""";

            await _wsService.InitiateCallAsync(recipientId, ActiveCallId, offerJson, videoEnabled);
        }

        public async Task AnswerCallAsync(string callId)
        {
            ActiveCallId = callId;
            State = CallState.Connected;

            // In production: set remote description, create answer SDP
            var answerJson = """{"type":"answer","sdp":"placeholder_answer"}""";
            await _wsService.AnswerCallAsync(callId, answerJson);
        }

        public async Task EndCallAsync()
        {
            if (ActiveCallId == null) return;
            State = CallState.Ended;
            await _wsService.EndCallAsync(ActiveCallId);
            ActiveCallId = null;
            State = CallState.Idle;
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
            State = CallState.Idle;
            ActiveCallId = null;
            CallEnded?.Invoke(callId);
        }
    }
}
