using CommunityToolkit.Mvvm.ComponentModel;

namespace LinkUp.ViewModels.Settings
{
    public partial class GlobalNotificationsViewModel : ObservableObject
    {
        [ObservableProperty]
        public partial bool MessageNotificationsEnabled { get; set; }

        [ObservableProperty]
        public partial bool GroupNotificationsEnabled { get; set; }

        [ObservableProperty]
        public partial bool ShowPreview { get; set; }

        [ObservableProperty]
        public partial bool VibrateMessages { get; set; }

        [ObservableProperty]
        public partial bool VibrateGroups { get; set; }

        public GlobalNotificationsViewModel()
        {
            // Load from device Preferences
            MessageNotificationsEnabled = Preferences.Default.Get("notif.messages", true);
            GroupNotificationsEnabled = Preferences.Default.Get("notif.groups", true);
            ShowPreview = Preferences.Default.Get("notif.preview", true);
            VibrateMessages = Preferences.Default.Get("notif.vibrate_messages", true);
            VibrateGroups = Preferences.Default.Get("notif.vibrate_groups", true);
        }

        partial void OnMessageNotificationsEnabledChanged(bool value) =>
            Preferences.Default.Set("notif.messages", value);

        partial void OnGroupNotificationsEnabledChanged(bool value) =>
            Preferences.Default.Set("notif.groups", value);

        partial void OnShowPreviewChanged(bool value) =>
            Preferences.Default.Set("notif.preview", value);

        partial void OnVibrateMessagesChanged(bool value) =>
            Preferences.Default.Set("notif.vibrate_messages", value);

        partial void OnVibrateGroupsChanged(bool value) =>
            Preferences.Default.Set("notif.vibrate_groups", value);
    }
}
