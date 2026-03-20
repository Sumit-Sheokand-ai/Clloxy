using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Auth
{
    public partial class PhoneEntryViewModel : ObservableObject
    {
        private readonly IAuthService _authService;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
        public partial string PhoneNumber { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
        public partial string DisplayName { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial bool IsNewUser { get; set; }

        public PhoneEntryViewModel(IAuthService authService)
        {
            _authService = authService;
            PhoneNumber = string.Empty;
            DisplayName = string.Empty;
            IsNewUser = true;
        }

        private bool CanContinue =>
            !IsLoading &&
            !string.IsNullOrWhiteSpace(PhoneNumber) &&
            PhoneNumber.StartsWith('+') &&
            PhoneNumber.Length >= 8 &&
            (!IsNewUser || !string.IsNullOrWhiteSpace(DisplayName));

        [RelayCommand(CanExecute = nameof(CanContinue))]
        private async Task ContinueAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                var purpose = IsNewUser ? "REGISTER" : "LOGIN";
                var phone = PhoneNumber.Trim();
                var name = DisplayName.Trim();

                var result = await _authService.RequestOtpAsync(phone, purpose, IsNewUser ? name : null);
                if (!result.Success)
                {
                    ErrorMessage = result.Error ?? "Failed to send verification code";
                    return;
                }

                var navParams = new Dictionary<string, object>
                {
                    { "Phone", phone },
                    { "Purpose", purpose },
                    { "DisplayName", name },
                };
                await Shell.Current.GoToAsync("Verification", navParams);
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
        private void ToggleMode()
        {
            IsNewUser = !IsNewUser;
            ErrorMessage = null;
        }
    }
}
