namespace LinkUp.Controls
{
    public partial class InAppNotificationBanner : ContentView
    {
        public static readonly BindableProperty SenderNameProperty =
            BindableProperty.Create(nameof(SenderName), typeof(string), typeof(InAppNotificationBanner), string.Empty);
        public static readonly BindableProperty SenderInitialProperty =
            BindableProperty.Create(nameof(SenderInitial), typeof(string), typeof(InAppNotificationBanner), "?");
        public static readonly BindableProperty PreviewProperty =
            BindableProperty.Create(nameof(Preview), typeof(string), typeof(InAppNotificationBanner), string.Empty);
        public static readonly BindableProperty TapCommandProperty =
            BindableProperty.Create(nameof(TapCommand), typeof(System.Windows.Input.ICommand), typeof(InAppNotificationBanner), null);

        public string SenderName { get => (string)GetValue(SenderNameProperty); set => SetValue(SenderNameProperty, value); }
        public string SenderInitial { get => (string)GetValue(SenderInitialProperty); set => SetValue(SenderInitialProperty, value); }
        public string Preview { get => (string)GetValue(PreviewProperty); set => SetValue(PreviewProperty, value); }
        public System.Windows.Input.ICommand? TapCommand { get => (System.Windows.Input.ICommand?)GetValue(TapCommandProperty); set => SetValue(TapCommandProperty, value); }

        public InAppNotificationBanner()
        {
            InitializeComponent();
        }
    }
}
