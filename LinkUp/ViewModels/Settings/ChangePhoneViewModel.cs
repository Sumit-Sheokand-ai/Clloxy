using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Settings
{
    public partial class ChangePhoneViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotLoading))]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsStep2))]
        public partial bool IsStep1 { get; set; } = true;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsStep1))]
        public partial bool IsStep2 { get; set; }

        [ObservableProperty]
        public partial string NewPhone { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string OtpCode { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        public bool IsNotLoading => !IsLoading;

        public ChangePhoneViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task SendOtpAsync()
        {
            if (string.IsNullOrWhiteSpace(NewPhone))
            {
                ErrorMessage = "Please enter a phone number.";
                return;
            }

            IsLoading = true;
            ErrorMessage = null;
            try
            {
                await _apiClient.PostVoidAsync("/api/users/me/change-phone/request",
                    new { newPhone = NewPhone.Trim() });
                IsStep1 = false;
                IsStep2 = true;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to send code: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task ConfirmChangeAsync()
        {
            if (OtpCode.Length < 6)
            {
                ErrorMessage = "Enter the 6-digit code.";
                return;
            }

            IsLoading = true;
            ErrorMessage = null;
            try
            {
                await _apiClient.PostVoidAsync("/api/users/me/change-phone/confirm",
                    new { newPhone = NewPhone.Trim(), otp = OtpCode });

                Preferences.Set("user_phone", NewPhone.Trim());
                await Shell.Current.CurrentPage.DisplayAlert(
                    "Success", "Your phone number has been changed.", "OK");
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Verification failed: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
