namespace Clloxy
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

            // Chat extended routes
            Routing.RegisterRoute("ChatPage", typeof(Pages.Main.ChatPage));
            Routing.RegisterRoute("ContactProfile", typeof(Pages.Main.ContactProfilePage));
            Routing.RegisterRoute("ForwardPicker", typeof(Pages.Main.ForwardPickerPage));
            Routing.RegisterRoute("StarredMessages", typeof(Pages.Main.StarredMessagesPage));
            Routing.RegisterRoute("StatusCompose", typeof(Pages.Status.StatusComposePage));
            Routing.RegisterRoute("StatusViewer", typeof(Pages.Status.StatusViewerPage));
            Routing.RegisterRoute("GroupInfoPage", typeof(Pages.Group.GroupInfoPage));
            Routing.RegisterRoute("CreatePoll", typeof(Pages.Group.CreatePollPage));
            Routing.RegisterRoute("TwoStep", typeof(Pages.Auth.TwoStepPage));
            Routing.RegisterRoute("BroadcastList", typeof(Pages.Main.BroadcastListPage));

            // Phase 4 & 5 routes
            Routing.RegisterRoute("LocationPicker", typeof(Pages.Main.LocationPickerPage));
            Routing.RegisterRoute("GifSearch", typeof(Pages.Main.GifSearchPage));
            Routing.RegisterRoute("CustomNotification", typeof(Pages.Settings.CustomNotificationPage));

            // Phase 5 — Search
            Routing.RegisterRoute("GlobalSearch", typeof(Pages.Main.GlobalSearchPage));

            // Phase 7 — Media attachments
            Routing.RegisterRoute("StickerPicker", typeof(Pages.Main.StickerPickerPage));

            // Phase 8 — Channels & Communities
            Routing.RegisterRoute("ChannelPage", typeof(Pages.Main.ChannelPage));
            Routing.RegisterRoute("CreateChannel", typeof(Pages.Main.CreateChannelPage));
            Routing.RegisterRoute("CommunityList", typeof(Pages.Group.CommunityListPage));
            Routing.RegisterRoute("CommunityInfo", typeof(Pages.Group.CommunityInfoPage));
            Routing.RegisterRoute("CreateCommunity", typeof(Pages.Group.CreateCommunityPage));
            Routing.RegisterRoute("GroupMessageHistory", typeof(Pages.Group.GroupMessageHistoryPage));
            Routing.RegisterRoute("CommunityEvents", typeof(Pages.Community.CommunityEventsPage));

            // Phase 9 — Group calls
            Routing.RegisterRoute("GroupCall", typeof(Pages.Call.GroupCallPage));

            // Phase 10 — Privacy & notifications
            Routing.RegisterRoute("PrivacySettings", typeof(Pages.Settings.PrivacySettingsPage));
            Routing.RegisterRoute("GlobalNotifications", typeof(Pages.Settings.GlobalNotificationsPage));
            Routing.RegisterRoute("DisappearingMessages", typeof(Pages.Settings.DisappearingMessagesPage));

            // Phase 13 & 14 — Backup & QR
            Routing.RegisterRoute("ChatBackup", typeof(Pages.Settings.ChatBackupPage));
            Routing.RegisterRoute("QrCodeProfile", typeof(Pages.Settings.QrCodeProfilePage));

            // Sprint 1 — Message context menu
            Routing.RegisterRoute("MessageInfo", typeof(Pages.Main.MessageInfoPage));

            // Sprint 2 — New chat flow
            Routing.RegisterRoute("NewChat", typeof(Pages.Main.NewChatPage));

            // Sprint 3 — Media viewer + audio
            Routing.RegisterRoute("MediaViewer", typeof(Pages.Main.MediaViewerPage));

            // Sprint 5 — Group enhancements
            Routing.RegisterRoute("GroupChatPage", typeof(Pages.Group.GroupChatPage));

            // Sprint 6 — In-chat search
            Routing.RegisterRoute("InChatSearch", typeof(Pages.Main.InChatSearchPage));

            // Sprint 8 — Live location viewer
            Routing.RegisterRoute("LiveLocationViewer", typeof(Pages.Main.LiveLocationViewerPage));

            // Sprint 9 — Account management
            Routing.RegisterRoute("DeleteAccount", typeof(Pages.Settings.DeleteAccountPage));
            Routing.RegisterRoute("AccountInfo", typeof(Pages.Settings.AccountInfoPage));
            Routing.RegisterRoute("ChangePhone", typeof(Pages.Settings.ChangePhonePage));

            // Sprint 10 — Safety numbers
            Routing.RegisterRoute("SafetyNumber", typeof(Pages.Main.SafetyNumberPage));

            // Sprint Z — Onboarding
            Routing.RegisterRoute("Onboarding", typeof(Pages.Auth.OnboardingPage));

            // Task 10.1 — Business Catalog
            Routing.RegisterRoute("BusinessCatalog", typeof(Pages.Business.BusinessCatalogPage));

            // Phase 11 — WhatsApp feature parity
            Routing.RegisterRoute("KeptMessages", typeof(Pages.Main.KeptMessagesPage));
            Routing.RegisterRoute("StarredChannelUpdates", typeof(Pages.Main.StarredChannelUpdatesPage));
            Routing.RegisterRoute("QuickReplies", typeof(Pages.Settings.QuickRepliesPage));
            Routing.RegisterRoute("AwayMessage", typeof(Pages.Settings.AwayMessagePage));
            Routing.RegisterRoute("PrivacyCheckup", typeof(Pages.Settings.PrivacyCheckupPage));
            Routing.RegisterRoute("ManageFolders", typeof(Pages.Settings.ManageFoldersPage));
            Routing.RegisterRoute("StatusAudience", typeof(Pages.Settings.StatusAudiencePage));
            Routing.RegisterRoute("GroupEvents", typeof(Pages.Group.GroupEventsPage));
            Routing.RegisterRoute("createGroupEvent", typeof(Pages.Group.CreateGroupEventPage));
            Routing.RegisterRoute("VoiceChat", typeof(Pages.Group.VoiceChatPage));
        }

        public void ShowMainTabs()
        {
            MainTabBar.IsVisible = true;
            PhoneEntryShell.IsVisible = false;
            CurrentItem = MainTabBar;
        }

        public void ShowAuthFlow()
        {
            MainTabBar.IsVisible = false;
            PhoneEntryShell.IsVisible = true;
            CurrentItem = PhoneEntryShell;
        }
    }
}
