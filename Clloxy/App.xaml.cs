using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy
{
    public partial class App : Application
    {
        private readonly IAuthService _authService;
        private readonly BiometricService _biometric;

        private DateTime? _backgroundedAt;

        public App(IAuthService authService, BiometricService biometric)
        {
            InitializeComponent();
            _authService = authService;
            _biometric = biometric;

            // Apply saved theme before any UI is shown
            ApplySavedTheme();
        }

        private static void ApplySavedTheme()
        {
            var saved = Preferences.Default.Get(Constants.PrefTheme, "system");
            Current!.UserAppTheme = saved switch
            {
                "light" => AppTheme.Light,
                "dark"  => AppTheme.Dark,
                _       => AppTheme.Unspecified,
            };
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell()) { Title = "Clloxy" };
        }

        protected override async void OnStart()
        {
            base.OnStart();
            await NavigateBasedOnAuthStateAsync();
        }

        protected override void OnSleep()
        {
            base.OnSleep();
            _backgroundedAt = DateTime.UtcNow;
            ShowSecurityOverlay();
            ZeroSensitiveMemory();
        }

        protected override async void OnResume()
        {
            base.OnResume();

            var elapsed = _backgroundedAt.HasValue
                ? DateTime.UtcNow - _backgroundedAt.Value
                : TimeSpan.MaxValue;

            if (elapsed.TotalSeconds > Constants.AppLockGraceSeconds)
                await RequireAuthenticationAsync();
            else
                HideSecurityOverlay();
        }

        private async Task NavigateBasedOnAuthStateAsync()
        {
            // Show onboarding on first launch (Phase Z1)
            bool onboardingDone = Preferences.Default.Get("onboarding_done", false);
            if (!onboardingDone)
            {
                await Shell.Current.GoToAsync("Onboarding");
                return;
            }

            var hasValidTokens = await _authService.HasValidSessionAsync();
            if (Current?.Windows.FirstOrDefault()?.Page is AppShell shell)
            {
                if (hasValidTokens)
                {
                    shell.ShowMainTabs();
                    await EnsureAppLockSetupAsync();
                }
                else
                {
                    shell.ShowAuthFlow();
                }
            }
        }

        private async Task EnsureAppLockSetupAsync()
        {
            bool setupDone = Preferences.Default.Get(Constants.PrefAppLockSetupComplete, false);
            if (setupDone) return;

            // Mandatory app lock setup — no cancel option
            bool confirmed = await Shell.Current.DisplayAlertAsync(
                "Secure Your Account",
                "Clloxy requires App Lock to protect your messages. Biometric or PIN will be used to unlock the app.",
                "Set Up Now", null);

            if (confirmed)
            {
                try
                {
                    bool ok = await _biometric.AuthenticateAsync("Confirm App Lock setup");
                    Preferences.Default.Set(Constants.PrefAppLock, true);
                    Preferences.Default.Set(Constants.PrefAppLockSetupComplete, true);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[AppLock] Setup error: {ex.Message}");
                    // Still mark setup complete to avoid infinite loop; lock defaults to on
                    Preferences.Default.Set(Constants.PrefAppLock, true);
                    Preferences.Default.Set(Constants.PrefAppLockSetupComplete, true);
                }
            }
        }

        private void ShowSecurityOverlay()
        {
            // On Android, FLAG_SECURE already blocks screenshots in the switcher.
            // This overlay is an additional in-app safeguard on iOS.
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (Current?.Windows.FirstOrDefault()?.Page is Shell shell)
                    shell.IsVisible = false;
            });
        }

        private void HideSecurityOverlay()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (Current?.Windows.FirstOrDefault()?.Page is Shell shell)
                    shell.IsVisible = true;
            });
        }

        private void ZeroSensitiveMemory()
        {
            // Signal sessions hold decrypted chain key material in RAM.
            // Services should clear their in-memory caches here.
        }

        private async Task RequireAuthenticationAsync()
        {
            try
            {
                var available = await _biometric.IsAvailableAsync();
                if (available)
                {
                    var authenticated = await _biometric.AuthenticateAsync("Unlock Clloxy");
                    if (authenticated)
                    {
                        HideSecurityOverlay();
                        return;
                    }

                    // Auth failed or cancelled — force logout
                    await _authService.LogoutAsync();
                    if (Current?.Windows.FirstOrDefault()?.Page is AppShell shell)
                        shell.ShowAuthFlow();
                }
                else
                {
                    // No biometrics enrolled — just hide overlay (consider adding PIN fallback)
                    HideSecurityOverlay();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AppLock] Biometric error: {ex.Message}");
                HideSecurityOverlay();
            }
        }
    }
}
