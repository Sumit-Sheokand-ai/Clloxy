using LinkUp.Services.Abstractions;

namespace LinkUp.Pages.Settings
{
    public partial class SettingsPage : ContentPage
    {
        private readonly IAuthService _authService;

        public SettingsPage(IAuthService authService)
        {
            InitializeComponent();
            _authService = authService;
        }

        private async void OnLinkedDevicesTapped(object? sender, EventArgs e)
        {
            await Shell.Current.GoToAsync("LinkedDevices");
        }

        private async void OnLogoutTapped(object? sender, EventArgs e)
        {
            var confirm = await DisplayAlertAsync("Log Out", "Are you sure you want to log out?", "Log Out", "Cancel");
            if (!confirm) return;
            await _authService.LogoutAsync();
            if (Shell.Current is AppShell shell)
                shell.ShowAuthFlow();
        }

        private async void OnLogoutAllTapped(object? sender, EventArgs e)
        {
            var confirm = await DisplayAlertAsync(
                "Log Out All Devices",
                "This will end all active sessions on all devices. Continue?",
                "Log Out All", "Cancel");
            if (!confirm) return;
            await _authService.LogoutAllDevicesAsync();
            if (Shell.Current is AppShell shell)
                shell.ShowAuthFlow();
        }
    }
}
