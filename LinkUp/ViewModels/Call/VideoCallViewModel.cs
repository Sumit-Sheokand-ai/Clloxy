using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services;

namespace LinkUp.ViewModels.Call
{
    [QueryProperty(nameof(PeerId), "peerId")]
    public partial class VideoCallViewModel : ObservableObject
    {
        private readonly CallService _callService;

        [ObservableProperty]
        public partial string PeerId { get; set; }

        [ObservableProperty]
        public partial bool IsCameraOn { get; set; }

        [ObservableProperty]
        public partial bool IsMuted { get; set; }

        [ObservableProperty]
        public partial bool IsFrontCamera { get; set; }

        [ObservableProperty]
        public partial CallState CallState { get; set; }

        public VideoCallViewModel(CallService callService)
        {
            _callService = callService;
            PeerId = string.Empty;
            IsCameraOn = true;
            IsFrontCamera = true;
            _callService.CallConnected += id => CallState = CallState.Connected;
            _callService.CallEnded += _ =>
                MainThread.BeginInvokeOnMainThread(async () =>
                    await Shell.Current.GoToAsync(".."));
        }

        [RelayCommand]
        private async Task InitiateVideoCallAsync()
        {
            await _callService.InitiateCallAsync(PeerId, videoEnabled: true);
            CallState = CallState.Calling;
        }

        [RelayCommand]
        private void ToggleCamera()
        {
            IsCameraOn = !IsCameraOn;
            // In production: enable/disable local video track
        }

        [RelayCommand]
        private void FlipCamera()
        {
            IsFrontCamera = !IsFrontCamera;
            // In production: switch camera device
        }

        [RelayCommand]
        private void ToggleMute() => IsMuted = !IsMuted;

        [RelayCommand]
        private async Task HangUpAsync()
        {
            await _callService.EndCallAsync();
            await Shell.Current.GoToAsync("..");
        }
    }
}
