namespace Clloxy.Controls;

public partial class TypingIndicator : ContentView
{
    public TypingIndicator()
    {
        InitializeComponent();
        StartAnimation();
    }

    private void StartAnimation()
    {
        // Stagger pulsing animation on each dot
        AnimateDot(Dot1, 0);
        AnimateDot(Dot2, 250);
        AnimateDot(Dot3, 500);
    }

    private static async void AnimateDot(View dot, uint delay)
    {
        await Task.Delay((int)delay);
        while (true)
        {
            await dot.FadeToAsync(0.3, 300);
            await dot.FadeToAsync(1.0, 300);
            await Task.Delay(400);
        }
    }
}
