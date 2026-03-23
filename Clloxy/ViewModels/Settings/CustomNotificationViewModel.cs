using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Clloxy.ViewModels.Settings
{
    [QueryProperty(nameof(ConversationId), "ConversationId")]
    public partial class CustomNotificationViewModel : ObservableObject
    {
        [ObservableProperty]
        public partial string ConversationId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool UseCustom { get; set; }

        [ObservableProperty]
        public partial string SelectedRingtone { get; set; } = "Default";

        [ObservableProperty]
        public partial bool VibrationEnabled { get; set; } = true;

        [ObservableProperty]
        public partial bool ShowPreview { get; set; } = true;

        [ObservableProperty]
        public partial bool IsMuted { get; set; }

        public string MuteDurationLabel => IsMuted ? "Notifications silenced" : "Receive all notifications";

        partial void OnConversationIdChanged(string value) => LoadPrefs();

        partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(MuteDurationLabel));

        private void LoadPrefs()
        {
            if (string.IsNullOrEmpty(ConversationId)) return;
            var key = $"notif.{ConversationId}";
            UseCustom         = Preferences.Default.Get($"{key}.custom", false);
            SelectedRingtone  = Preferences.Default.Get($"{key}.ringtone", "Default");
            VibrationEnabled  = Preferences.Default.Get($"{key}.vibrate", true);
            ShowPreview       = Preferences.Default.Get($"{key}.preview", true);
            IsMuted           = Preferences.Default.Get($"{key}.muted", false);
        }

        private void SavePrefs()
        {
            if (string.IsNullOrEmpty(ConversationId)) return;
            var key = $"notif.{ConversationId}";
            Preferences.Default.Set($"{key}.custom", UseCustom);
            Preferences.Default.Set($"{key}.ringtone", SelectedRingtone);
            Preferences.Default.Set($"{key}.vibrate", VibrationEnabled);
            Preferences.Default.Set($"{key}.preview", ShowPreview);
            Preferences.Default.Set($"{key}.muted", IsMuted);
        }

        partial void OnUseCustomChanged(bool value) => SavePrefs();
        partial void OnVibrationEnabledChanged(bool value) => SavePrefs();
        partial void OnShowPreviewChanged(bool value) => SavePrefs();

        [RelayCommand]
        private async Task PickRingtoneAsync()
        {
            var choice = await Shell.Current.DisplayActionSheetAsync(
                "Notification Tone", "Cancel", null,
                "Default", "Chime", "Bell", "Pop", "None");
            if (choice == null || choice == "Cancel") return;
            SelectedRingtone = choice;
            SavePrefs();
        }

        [RelayCommand]
        private async Task ResetToDefaultAsync()
        {
            var confirm = await Shell.Current.DisplayAlertAsync(
                "Reset Notifications",
                "Reset this chat's notifications to the default settings?",
                "Reset", "Cancel");
            if (!confirm) return;

            UseCustom = false;
            SelectedRingtone = "Default";
            VibrationEnabled = true;
            ShowPreview = true;
            IsMuted = false;
            SavePrefs();
        }
    }
}
