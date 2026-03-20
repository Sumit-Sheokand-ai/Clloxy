using Android.App;
using Android.Content.PM;
using Android.Views;

namespace LinkUp
{
    [Activity(
        Theme = "@style/Maui.SplashTheme",
        MainLauncher = true,
        LaunchMode = LaunchMode.SingleTop,
        ConfigurationChanges =
            ConfigChanges.ScreenSize |
            ConfigChanges.Orientation |
            ConfigChanges.UiMode |
            ConfigChanges.ScreenLayout |
            ConfigChanges.SmallestScreenSize |
            ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // FLAG_SECURE: prevents screenshots and screen recording,
            // and marks this window as secure in the app switcher.
            Window!.SetFlags(WindowManagerFlags.Secure, WindowManagerFlags.Secure);
        }
    }
}
