using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Settings
{
    public partial class QrCodeProfileViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthService _authService;
        private string? _qrTempPath;

        [ObservableProperty] public partial ImageSource? QrCodeImageSource { get; set; }
        [ObservableProperty] public partial bool HasQrCode { get; set; }
        [ObservableProperty] public partial bool IsGenerating { get; set; }
        [ObservableProperty] public partial string PhoneNumber { get; set; } = string.Empty;

        public QrCodeProfileViewModel(IApiClient apiClient, IAuthService authService)
        {
            _apiClient = apiClient;
            _authService = authService;
        }

        public async Task GenerateQrAsync()
        {
            IsGenerating = true;
            try
            {
                var me = await _apiClient.GetDataAsync<MeResponse>("/api/users/me");
                if (me == null) return;

                PhoneNumber = me.Phone ?? string.Empty;
                var qrContent = $"linkup://add?phone={Uri.EscapeDataString(me.Phone ?? "")}";

                // Store QR content for display via XAML BarcodeGeneratorView (ZXing.Net.Maui)
                // Programmatic QR generation is handled in the View via BarcodeGeneratorView binding.
                System.Diagnostics.Debug.WriteLine($"[QR] Content: {qrContent}");
                QrCodeImageSource = null; // rendered in XAML via BarcodeGeneratorView

                HasQrCode = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[QR] Generate error: {ex.Message}");
            }
            finally { IsGenerating = false; }
        }

        [RelayCommand]
        private async Task ShareQrAsync()
        {
            if (_qrTempPath == null) return;
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "My LinkUp QR Code",
                File = new ShareFile(_qrTempPath),
            });
        }

        [RelayCommand]
        private async Task ScanQrAsync()
        {
            // Navigate to a camera scan page or use ZXing.Net.Maui CameraView
            await Shell.Current.DisplayAlert("Scan QR", "Point camera at a LinkUp QR code.", "OK");
        }

        private class MeResponse
        {
            public string? Phone { get; set; }
        }
    }
}
