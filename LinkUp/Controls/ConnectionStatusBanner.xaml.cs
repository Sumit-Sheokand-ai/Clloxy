namespace LinkUp.Controls
{
    public partial class ConnectionStatusBanner : ContentView
    {
        public static readonly BindableProperty StatusTextProperty =
            BindableProperty.Create(nameof(StatusText), typeof(string), typeof(ConnectionStatusBanner), "Connecting…");

        public static readonly BindableProperty IsConnectingProperty =
            BindableProperty.Create(nameof(IsConnecting), typeof(bool), typeof(ConnectionStatusBanner), true);

        public string StatusText
        {
            get => (string)GetValue(StatusTextProperty);
            set => SetValue(StatusTextProperty, value);
        }

        public bool IsConnecting
        {
            get => (bool)GetValue(IsConnectingProperty);
            set => SetValue(IsConnectingProperty, value);
        }

        public ConnectionStatusBanner()
        {
            InitializeComponent();
        }
    }
}
