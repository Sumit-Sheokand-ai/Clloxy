using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Auth
{
    public partial class TwoStepViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanEnable))]
        public partial string Pin { get; set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanEnable))]
        public partial string ConfirmPin { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string Hint { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial bool IsEnabled { get; set; }

        [ObservableProperty]
        public partial bool IsBusy { get; set; }

        public bool CanEnable => Pin.Length == 6 && ConfirmPin.Length == 6 && !IsBusy;

        public TwoStepViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task EnableAsync()
        {
            if (Pin != ConfirmPin)
            {
                ErrorMessage = "PINs do not match";
                return;
            }
            IsBusy = true;
            ErrorMessage = null;
            try
            {
                await _apiClient.PutAsync<object>("/api/auth/two-step", new
                {
                    pin = Pin,
                    hint = string.IsNullOrWhiteSpace(Hint) ? null : Hint,
                });
                IsEnabled = true;
                await Shell.Current.CurrentPage.DisplayAlert("Enabled", "Two-step verification is now active.", "OK");
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task DisableAsync()
        {
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                "Disable", "Disable two-step verification?", "Disable", "Cancel");
            if (!confirm) return;
            IsBusy = true;
            try
            {
                await _apiClient.DeleteVoidAsync("/api/auth/two-step");
                IsEnabled = false;
                Pin = ConfirmPin = Hint = string.Empty;
            }
            catch { }
            finally { IsBusy = false; }
        }
    }
}
