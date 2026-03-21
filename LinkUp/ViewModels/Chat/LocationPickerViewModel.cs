using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    [QueryProperty(nameof(RecipientId), "RecipientId")]
    [QueryProperty(nameof(GroupId), "GroupId")]
    public partial class LocationPickerViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly LiveLocationService _liveLocationService;

        [ObservableProperty]
        public partial double Latitude { get; set; }

        [ObservableProperty]
        public partial double Longitude { get; set; }

        [ObservableProperty]
        public partial string LocationLabel { get; set; } = "Tap map to select location";

        [ObservableProperty]
        public partial bool HasLocation { get; set; }

        [ObservableProperty]
        public partial bool IsLiveLocation { get; set; }

        [ObservableProperty]
        public partial int LiveDurationMinutes { get; set; } = 15;

        [ObservableProperty]
        public partial string RecipientId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string? GroupId { get; set; }

        public IReadOnlyList<int> DurationOptions { get; } = new[] { 15, 60, 480 };

        public string SendButtonText => IsLiveLocation ? "Start Live Location" : "Send Location";

        partial void OnIsLiveLocationChanged(bool value) => OnPropertyChanged(nameof(SendButtonText));

        public string CoordinatesText =>
            HasLocation ? $"{Latitude:F6}, {Longitude:F6}" : string.Empty;

        public LocationPickerViewModel(IApiClient apiClient, LiveLocationService liveLocationService)
        {
            _apiClient = apiClient;
            _liveLocationService = liveLocationService;
        }

        [RelayCommand]
        private async Task UseCurrentLocationAsync()
        {
            try
            {
                var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                if (status != PermissionStatus.Granted)
                {
                    await Shell.Current.DisplayAlertAsync("Permission Required",
                        "Location access is needed to share your location.", "OK");
                    return;
                }

                var location = await Geolocation.Default.GetLastKnownLocationAsync()
                    ?? await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium));

                if (location == null) return;

                Latitude = location.Latitude;
                Longitude = location.Longitude;
                HasLocation = true;
                LocationLabel = "Current Location";
                OnPropertyChanged(nameof(CoordinatesText));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Location] Error: {ex.Message}");
                await Shell.Current.DisplayAlertAsync("Error",
                    "Could not get your current location. Please try again.", "OK");
            }
        }

        [RelayCommand]
        private async Task SendLocationAsync()
        {
            if (!HasLocation) return;

            if (IsLiveLocation)
            {
                await StartLiveLocationAsync();
                return;
            }

            // Static location — pass result back via navigation parameter
            var result = new Dictionary<string, object>
            {
                { "latitude", Latitude },
                { "longitude", Longitude },
                { "label", LocationLabel },
            };
            await Shell.Current.GoToAsync("..", result);
        }

        [RelayCommand]
        private async Task StartLiveLocationAsync()
        {
            if (!HasLocation) return;
            try
            {
                var expiresAt = DateTime.UtcNow.AddMinutes(LiveDurationMinutes).ToString("o");
                var body = new
                {
                    recipientId = string.IsNullOrEmpty(RecipientId) ? null : RecipientId,
                    groupId = GroupId,
                    latitude = Latitude,
                    longitude = Longitude,
                    expiresAt,
                };
                var response = await _apiClient.PostDataAsync<LiveLocationResponse>(
                    "/api/live-location/start", body);
                if (response?.LocationId == null) return;

                await _liveLocationService.StartAsync(response.LocationId);
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
            }
        }

        private class LiveLocationResponse
        {
            public string? LocationId { get; set; }
        }
    }
}
