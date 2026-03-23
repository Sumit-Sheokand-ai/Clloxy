using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Auth
{
    [QueryProperty(nameof(Phone), "Phone")]
    [QueryProperty(nameof(Purpose), "Purpose")]
    [QueryProperty(nameof(DisplayName), "DisplayName")]
    public partial class VerificationViewModel : ObservableObject
    {
        private readonly IAuthService _authService;
        private readonly ISecureStorageService _secureStorage;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(VerifyCommand))]
        public partial string Code { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial string Phone { get; set; }

        [ObservableProperty]
        public partial string Purpose { get; set; }

        [ObservableProperty]
        public partial string DisplayName { get; set; }

        [ObservableProperty]
        public partial int ResendCountdown { get; set; }

        [ObservableProperty]
        public partial bool CanResend { get; set; }

        private bool CanVerify =>
            !IsLoading && Code.Length == 6 && Code.All(char.IsDigit);

        public VerificationViewModel(IAuthService authService, ISecureStorageService secureStorage)
        {
            _authService = authService;
            _secureStorage = secureStorage;
            Code = string.Empty;
            Phone = string.Empty;
            Purpose = "LOGIN";
            DisplayName = string.Empty;
            ResendCountdown = 60;
        }

        public void OnPageAppearing()
        {
            StartResendCountdown();
        }

        private void StartResendCountdown()
        {
            ResendCountdown = 60;
            CanResend = false;

            Task.Run(async () =>
            {
                while (ResendCountdown > 0)
                {
                    await Task.Delay(1000);
                    MainThread.BeginInvokeOnMainThread(() => ResendCountdown--);
                }
                MainThread.BeginInvokeOnMainThread(() => CanResend = true);
            });
        }

        /// <summary>
        /// MAUI Shell navigation can decode '+' as a space in URL query parameters.
        /// This property normalises the phone before any API call.
        /// </summary>
        private string NormalizedPhone
        {
            get
            {
                // Decode percent-encoding BEFORE trimming so a leading space
                // ('+' decoded by MAUI Shell query-param handling) is still visible.
                var p = Uri.UnescapeDataString(Phone ?? string.Empty);
                if (p.Length > 0 && p[0] == ' ')
                    p = '+' + p[1..];
                return p.Trim();
            }
        }

        [RelayCommand(CanExecute = nameof(CanVerify))]
        private async Task VerifyAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                var phone = NormalizedPhone;
                // Decode DisplayName — Shell nav can URL-encode it; empty string must become null
                // so the backend's Zod min(1) check isn't violated.
                var displayName = string.IsNullOrWhiteSpace(DisplayName)
                    ? null
                    : Uri.UnescapeDataString(DisplayName.Trim()).Replace('+', ' ');
                var result = await _authService.VerifyOtpAsync(
                    phone, Code.Trim(), Purpose,
                    Purpose == "REGISTER" ? displayName : null);

                if (!result.Success)
                {
                    ErrorMessage = result.Error ?? "Invalid or expired code";
                    Code = string.Empty;
                    return;
                }

                if (!string.IsNullOrWhiteSpace(displayName))
                    await _secureStorage.SetAsync(Constants.AuthDisplayName, displayName);
                if (!string.IsNullOrWhiteSpace(phone))
                    await _secureStorage.SetAsync(Constants.AuthPhone, phone);

                if (Shell.Current is AppShell shell)
                    shell.ShowMainTabs();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Network error: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task ResendAsync()
        {
            if (!CanResend) return;

            try
            {
                var result = await _authService.RequestOtpAsync(NormalizedPhone, Purpose, DisplayName);
                if (result.Success)
                {
                    ErrorMessage = null;
                    StartResendCountdown();
                }
                else
                {
                    ErrorMessage = result.Error ?? "Could not resend code";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Could not resend: {ex.Message}";
            }
        }
    }
}
