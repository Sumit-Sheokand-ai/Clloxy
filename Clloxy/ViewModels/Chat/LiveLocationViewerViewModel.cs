using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    [QueryProperty(nameof(LocationId), "locationId")]
    [QueryProperty(nameof(SenderId), "senderId")]
    [QueryProperty(nameof(SenderName), "senderName")]
    public partial class LiveLocationViewerViewModel : ObservableObject
    {
        private readonly WebSocketService _wsService;
        private readonly IApiClient _apiClient;
        private readonly IAuthService _authService;

        [ObservableProperty]
        public partial string LocationId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SenderId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SenderName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial double Latitude { get; set; }

        [ObservableProperty]
        public partial double Longitude { get; set; }

        [ObservableProperty]
        public partial bool IsActive { get; set; }

        [ObservableProperty]
        public partial bool IsOwnLocation { get; set; }

        [ObservableProperty]
        public partial string TimeRemaining { get; set; } = "—";

        [ObservableProperty]
        public partial string LocationSummary { get; set; } = "Waiting for location…";

        private IDispatcherTimer? _refreshTimer;

        public LiveLocationViewerViewModel(
            WebSocketService wsService,
            IApiClient apiClient,
            IAuthService authService)
        {
            _wsService = wsService;
            _apiClient = apiClient;
            _authService = authService;
        }

        [RelayCommand]
        private void StartListening()
        {
            _wsService.LiveLocationUpdate += OnLiveLocationUpdate;
            IsActive = true;
        }

        [RelayCommand]
        private void StopListening()
        {
            _wsService.LiveLocationUpdate -= OnLiveLocationUpdate;
            _refreshTimer?.Stop();
        }

        private void OnLiveLocationUpdate(string locationId, double lat, double lng)
        {
            if (locationId != LocationId) return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                Latitude = lat;
                Longitude = lng;
                LocationSummary = $"Lat: {lat:F5}, Lng: {lng:F5}";
            });
        }

        [RelayCommand]
        private async Task StopSharingAsync()
        {
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/live-location/{LocationId}");
                IsActive = false;
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LiveLoc] Stop error: {ex.Message}");
            }
        }
    }
}
