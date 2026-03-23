using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;

namespace Clloxy.ViewModels.Call
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    [QueryProperty(nameof(IncomingCallId), "callId")]
    public partial class VideoCallViewModel : ObservableObject
    {
        private readonly CallService _callService;

        [ObservableProperty]
        public partial string PeerId { get; set; }

        [ObservableProperty]
        public partial string PeerName { get; set; }

        [ObservableProperty]
        public partial string? IncomingCallId { get; set; }

        [ObservableProperty]
        public partial bool IsCameraOn { get; set; } = true;

        [ObservableProperty]
        public partial bool IsMuted { get; set; }

        [ObservableProperty]
        public partial bool IsFrontCamera { get; set; } = true;

        [ObservableProperty]
        public partial CallState CallState { get; set; }

        /// <summary>
        /// LiveKit WebView URL for video+audio call.
        /// Format: {LiveKitUrl}/call-client?token={token}&room={room}
        /// </summary>
        [ObservableProperty]
        public partial string? LiveKitWebViewUrl { get; set; }

        public VideoCallViewModel(CallService callService)
        {
            _callService = callService;
            PeerId = string.Empty;
            PeerName = string.Empty;
            _callService.CallConnected += id =>
            {
                CallState = CallState.Connected;
                MainThread.BeginInvokeOnMainThread(BuildWebViewUrl);
            };
            _callService.CallEnded += _ =>
                MainThread.BeginInvokeOnMainThread(async () =>
                    await Shell.Current.GoToAsync(".."));
        }

        [RelayCommand]
        private async Task InitiateVideoCallAsync()
        {
            try
            {
                await _callService.InitiateCallAsync(PeerId, videoEnabled: true);
                CallState = CallState.Calling;
                BuildWebViewUrl();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VideoCall] Initiate failed: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task AnswerAsync()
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
                System.Diagnostics.Debug.WriteLine($"[VideoCall] Answer failed: {ex.Message}");
            }
        }

        [RelayCommand]
        private void ToggleCamera()
        {
            IsCameraOn = !IsCameraOn;
            _callService.SetCameraEnabled(IsCameraOn);
        }

        [RelayCommand]
        private void FlipCamera() => IsFrontCamera = !IsFrontCamera;

        [RelayCommand]
        private void ToggleMute()
        {
            IsMuted = !IsMuted;
            _callService.SetMuted(IsMuted);
        }

        [RelayCommand]
        private async Task HangUpAsync()
        {
            await _callService.EndCallAsync();
            await Shell.Current.GoToAsync("..");
        }

        private void BuildWebViewUrl()
        {
            if (string.IsNullOrEmpty(_callService.LiveKitToken)) return;
            var baseUrl = $"{_callService.LiveKitUrl}/call-client";
            var token = Uri.EscapeDataString(_callService.LiveKitToken);
            var room = Uri.EscapeDataString(_callService.RoomName ?? "");
            LiveKitWebViewUrl = $"{baseUrl}?token={token}&room={room}";
        }
    }
}
