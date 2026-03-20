using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services;

namespace LinkUp.ViewModels.Call
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    public partial class VoiceCallViewModel : ObservableObject
    {
        private readonly CallService _callService;
        private DateTime _callStartTime;
        private System.Timers.Timer? _durationTimer;

        [ObservableProperty]
        public partial string PeerId { get; set; }

        [ObservableProperty]
        public partial string PeerName { get; set; }

        [ObservableProperty]
        public partial string CallDuration { get; set; }

        [ObservableProperty]
        public partial CallState CallState { get; set; }

        [ObservableProperty]
        public partial bool IsMuted { get; set; }

        [ObservableProperty]
        public partial bool IsSpeakerOn { get; set; }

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
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Call failed: {ex.Message}");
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
            // In production: mute local audio track
        }

        [RelayCommand]
        private void ToggleSpeaker()
        {
            IsSpeakerOn = !IsSpeakerOn;
            // In production: switch audio output
        }

        private void OnCallConnected(string callId)
        {
            _callStartTime = DateTime.UtcNow;
            CallState = CallState.Connected;
            StartTimer();
        }

        private void OnCallEnded(string callId)
        {
            StopTimer();
            CallState = CallState.Ended;
            MainThread.BeginInvokeOnMainThread(async () =>
                await Shell.Current.GoToAsync(".."));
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
