using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;

namespace Clloxy.ViewModels.Call
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    [QueryProperty(nameof(IncomingCallId), "callId")]
    public partial class VoiceCallViewModel : ObservableObject
    {
        private readonly CallService _callService;
        private DateTime _callStartTime;
        private System.Timers.Timer? _durationTimer;

        [ObservableProperty]
        public partial string PeerId { get; set; }

        [ObservableProperty]
        public partial string PeerName { get; set; }

        /// <summary>Set when navigated to from an incoming call notification.</summary>
        [ObservableProperty]
        public partial string? IncomingCallId { get; set; }

        [ObservableProperty]
        public partial string CallDuration { get; set; }

        [ObservableProperty]
        public partial CallState CallState { get; set; }

        [ObservableProperty]
        public partial bool IsMuted { get; set; }

        [ObservableProperty]
        public partial bool IsSpeakerOn { get; set; }

        /// <summary>
        /// LiveKit WebView URL for audio. Populated once the call room is ready.
        /// Format: {LiveKitUrl}?token={LiveKitToken}&roomName={RoomName}&audioOnly=true
        /// The call page shows a WebView bound to this URL to handle actual WebRTC audio.
        /// </summary>
        [ObservableProperty]
        public partial string? LiveKitWebViewUrl { get; set; }

        public VoiceCallViewModel(CallService callService)
        {
            _callService = callService;
            PeerId = string.Empty;
            PeerName = string.Empty;
            CallDuration = "00:00";
            _callService.CallConnected += OnCallConnected;
            _callService.CallEnded += OnCallEnded;
        }

        [RelayCommand]
        private async Task InitiateCallAsync()
        {
            try
            {
                await _callService.InitiateCallAsync(PeerId, videoEnabled: false);
                CallState = CallState.Calling;
                BuildWebViewUrl();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VoiceCall] Initiate failed: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task AnswerCallAsync()
        {
            try
            {
                var callId = IncomingCallId ?? _callService.ActiveCallId;
                if (callId == null) return;
                await _callService.AnswerCallAsync(callId);
                BuildWebViewUrl();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VoiceCall] Answer failed: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task HangUpAsync()
        {
            StopTimer();
            await _callService.EndCallAsync();
            await Shell.Current.GoToAsync("..");
        }

        [RelayCommand]
        private void ToggleMute()
        {
            IsMuted = !IsMuted;
            _callService.SetMuted(IsMuted);
        }

        [RelayCommand]
        private void ToggleSpeaker()
        {
            IsSpeakerOn = !IsSpeakerOn;
        }

        private void OnCallConnected(string callId)
        {
            _callStartTime = DateTime.UtcNow;
            CallState = CallState.Connected;
            BuildWebViewUrl();
            StartTimer();
        }

        private void OnCallEnded(string callId)
        {
            StopTimer();
            CallState = CallState.Ended;
            MainThread.BeginInvokeOnMainThread(async () =>
                await Shell.Current.GoToAsync(".."));
        }

        private void BuildWebViewUrl()
        {
            if (string.IsNullOrEmpty(_callService.LiveKitToken)) return;

            // The WebView loads a hosted LiveKit client page that handles WebRTC
            var baseUrl = $"{_callService.LiveKitUrl}/call-client";
            var token = Uri.EscapeDataString(_callService.LiveKitToken);
            var room = Uri.EscapeDataString(_callService.RoomName ?? "");
            LiveKitWebViewUrl = $"{baseUrl}?token={token}&room={room}&audioOnly=true";
        }

        private void StartTimer()
        {
            _durationTimer = new System.Timers.Timer(1000);
            _durationTimer.Elapsed += (_, _) =>
            {
                var elapsed = DateTime.UtcNow - _callStartTime;
                MainThread.BeginInvokeOnMainThread(() =>
                    CallDuration = elapsed.ToString(@"mm\:ss"));
            };
            _durationTimer.Start();
        }

        private void StopTimer()
        {
            _durationTimer?.Stop();
            _durationTimer?.Dispose();
            _durationTimer = null;
        }
    }
}
