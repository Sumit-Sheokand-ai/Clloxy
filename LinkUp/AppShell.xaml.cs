namespace LinkUp
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            // Named routes for push navigation
            Routing.RegisterRoute("Chat", typeof(Pages.Main.ChatPage));
            Routing.RegisterRoute("VerificationPage", typeof(Pages.Auth.VerificationPage));
            Routing.RegisterRoute("VoiceCall", typeof(Pages.Call.VoiceCallPage));
            Routing.RegisterRoute("VideoCall", typeof(Pages.Call.VideoCallPage));
            Routing.RegisterRoute("LinkedDevices", typeof(Pages.Settings.LinkedDevicesPage));
            Routing.RegisterRoute("LinkDevice", typeof(Pages.Settings.LinkDevicePage));

            // Group chat routes
            Routing.RegisterRoute("GroupListPage", typeof(Pages.Group.GroupListPage));
            Routing.RegisterRoute("CreateGroupPage", typeof(Pages.Group.CreateGroupPage));
            Routing.RegisterRoute("GroupChatPage", typeof(Pages.Group.GroupChatPage));

            // Settings sub-pages
            Routing.RegisterRoute("WallpaperPicker", typeof(Pages.Settings.WallpaperPickerPage));
            Routing.RegisterRoute("StorageData", typeof(Pages.Settings.StorageDataPage));
        }

        public void ShowMainTabs()
        {
            MainTabBar.IsVisible = true;
            PhoneEntryShell.IsVisible = false;
            VerificationShell.IsVisible = false;
            CurrentItem = MainTabBar;
        }

        public void ShowAuthFlow()
        {
            MainTabBar.IsVisible = false;
            PhoneEntryShell.IsVisible = true;
            VerificationShell.IsVisible = false;
            CurrentItem = PhoneEntryShell;
        }
    }
}
