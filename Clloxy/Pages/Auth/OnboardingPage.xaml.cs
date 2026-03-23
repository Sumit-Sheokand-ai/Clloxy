namespace Clloxy.Pages.Auth
{
    public partial class OnboardingPage : ContentPage
    {
        public static readonly List<OnboardingScreen> Screens = new()
        {
            new("🔒", "Privacy First",
                "Clloxy uses Signal Protocol end-to-end encryption. No one — not even us — can read your messages."),
            new("📞", "Connect Freely",
                "Chat, voice and video call with anyone. Your conversations stay private by default."),
            new("👆", "Get Started",
                "Allow contacts and optionally enable biometric lock for maximum security."),
        };

        public OnboardingPage()
        {
            InitializeComponent();
        }

        private async void OnPrimaryButtonClicked(object sender, EventArgs e)
        {
            var current = OnboardingCarousel.Position;
            if (current < Screens.Count - 1)
            {
                OnboardingCarousel.ScrollTo(current + 1);
                if (current == Screens.Count - 2)
                    PrimaryButton.Text = "Get Started";
            }
            else
            {
                Preferences.Set("onboarding_done", true);
                if (Shell.Current is AppShell appShell)
                    appShell.ShowAuthFlow();
                else
                    await Shell.Current.GoToAsync("//PhoneEntry");
            }
        }
    }

    public record OnboardingScreen(string Icon, string Title, string Description);
}
