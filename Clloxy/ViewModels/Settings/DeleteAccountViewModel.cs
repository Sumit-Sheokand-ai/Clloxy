using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class DeleteAccountViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthService _authService;

        [ObservableProperty]
        public partial string ConfirmPhone { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public DeleteAccountViewModel(IApiClient apiClient, IAuthService authService)
        {
            _apiClient = apiClient;
            _authService = authService;
        }

        [RelayCommand]
        private async Task DeleteAccountAsync()
        {
            if (string.IsNullOrWhiteSpace(ConfirmPhone))
            {
                await Shell.Current.CurrentPage.DisplayAlert("Error", "Please enter your phone number to confirm.", "OK");
                return;
            }

            var confirmed = await Shell.Current.CurrentPage.DisplayAlert(
                "Final Confirmation",
                "Are you absolutely sure? This cannot be undone.",
                "Yes, Delete",
                "Cancel");

            if (!confirmed) return;

            IsLoading = true;
            try
            {
                await _apiClient.DeleteVoidAsync("/api/users/me");
                await _authService.LogoutAsync();
                if (Shell.Current is Clloxy.AppShell appShell)
                    appShell.ShowAuthFlow();
            }
            catch (Exception ex)
            {
                await Shell.Current.CurrentPage.DisplayAlert("Error", ex.Message, "OK");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task CancelAsync()
        {
            await Shell.Current.GoToAsync("..");
        }
    }
}
