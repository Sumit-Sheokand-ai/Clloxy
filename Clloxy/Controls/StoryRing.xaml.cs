namespace Clloxy.Controls;

public partial class StoryRing : ContentView
{
    public static readonly BindableProperty IsUnseenProperty =
        BindableProperty.Create(nameof(IsUnseen), typeof(bool), typeof(StoryRing), false);

    public static readonly BindableProperty InitialsProperty =
        BindableProperty.Create(nameof(Initials), typeof(string), typeof(StoryRing), "?");

    public bool IsUnseen
    {
        get => (bool)GetValue(IsUnseenProperty);
        set => SetValue(IsUnseenProperty, value);
    }

    public string Initials
    {
        get => (string)GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    public StoryRing()
    {
        InitializeComponent();
    }
}
