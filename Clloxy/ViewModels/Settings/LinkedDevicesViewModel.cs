using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class LinkedDevicesViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<LinkedDevice> Devices { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? QrPayload { get; set; }

        [ObservableProperty]
        public partial bool IsShowingQr { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        public LinkedDevicesViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task LoadAsync()
        {
            IsLoading = true;
            ErrorMessage = null;
            try
            {
                var resp = await _apiClient.GetDataAsync<DeviceListResponse>("/api/devices");
                if (resp != null)
                {
                    Devices = new ObservableCollection<LinkedDevice>(resp.Devices.Select(d => new LinkedDevice
                    {
                        Id = d.Id,
                        Label = d.Label,
                        Platform = d.Platform,
                        LastActiveAt = d.LastActiveAt,
                        LinkedAt = d.LinkedAt,
                        IsCurrentDevice = d.IsCurrentDevice,
                    }));
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load devices: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task StartLinkingAsync()
        {
            IsShowingQr = false;
            ErrorMessage = null;
            try
            {
                var resp = await _apiClient.PostDataAsync<StartLinkResponse>("/api/devices/link/start", new { });
                if (resp?.QrPayload != null)
                {
                    QrPayload = resp.QrPayload;
                    IsShowingQr = true;
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to generate QR code: {ex.Message}";
            }
        }

        [RelayCommand]
        private void DismissQr()
        {
            IsShowingQr = false;
            QrPayload = null;
        }

        [RelayCommand]
        private async Task RevokeDeviceAsync(LinkedDevice device)
        {
            if (device.IsCurrentDevice)
            {
                await Shell.Current.DisplayAlert(
                    "Cannot revoke",
                    "You cannot remove the current device. Log out instead.",
                    "OK");
                return;
            }

            bool confirmed = await Shell.Current.DisplayAlert(
                "Remove device",
                $"Remove \"{device.Label}\"? This device will be logged out.",
                "Remove", "Cancel");

            if (!confirmed) return;

            try
            {
                await _apiClient.DeleteVoidAsync($"/api/devices/{device.Id}");
                Devices.Remove(device);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to remove device: {ex.Message}";
            }
        }

        private class DeviceListResponse
        {
            public List<DeviceDto> Devices { get; set; } = new();
        }

        private class DeviceDto
        {
            public string Id { get; set; } = "";
            public string Label { get; set; } = "Unknown device";
            public string Platform { get; set; } = "unknown";
            public DateTime? LastActiveAt { get; set; }
            public DateTime LinkedAt { get; set; }
            public bool IsCurrentDevice { get; set; }
        }

        private class StartLinkResponse
        {
            public string? QrPayload { get; set; }
            public int ExpiresInSeconds { get; set; }
        }
    }

    public partial class LinkedDevice : ObservableObject
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "Unknown device";
        public string Platform { get; set; } = "unknown";
        public DateTime? LastActiveAt { get; set; }
        public DateTime LinkedAt { get; set; }
        public bool IsCurrentDevice { get; set; }

        public string LastSeenText => LastActiveAt.HasValue
            ? $"Last seen {LastActiveAt.Value:MMM d, h:mm tt}"
            : $"Linked {LinkedAt:MMM d, yyyy}";

        public string PlatformIcon => Platform?.ToLowerInvariant() switch
        {
            "android" => "android",
            "ios" => "apple",
            "windows" => "windows",
            _ => "device_phone_mobile",
        };
    }
}
