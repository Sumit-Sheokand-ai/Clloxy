using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    public partial class ContactProfileViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial string PeerId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string PeerName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string DisplayName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string PhoneNumber { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string? About { get; set; }

        [ObservableProperty]
        public partial string? AvatarUrl { get; set; }

        [ObservableProperty]
        public partial string Initials { get; set; } = "?";

        [ObservableProperty]
        public partial string LastSeenText { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsBlocked { get; set; }

        public string BlockLabel => IsBlocked ? "Unblock" : "Block";

        public ContactProfileViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            try
            {
                var profile = await _apiClient.GetDataAsync<ProfileResponse>($"/api/users/{PeerId}/profile");
                if (profile != null)
                {
                    DisplayName = profile.DisplayName;
                    PhoneNumber = profile.PhoneNumber;
                    About = profile.About;
                    AvatarUrl = profile.AvatarUrl;
                    Initials = string.Concat(DisplayName.Split(' ').Select(w => w.FirstOrDefault()).Take(2)).ToUpper();
                    LastSeenText = profile.LastSeenAt.HasValue
                        ? $"Last seen {profile.LastSeenAt.Value:MMM d 'at' HH:mm}"
                        : string.Empty;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ContactProfile] Load error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task MessageAsync()
        {
            await Shell.Current.GoToAsync($"ChatPage?peerId={PeerId}&peerName={Uri.EscapeDataString(DisplayName)}");
        }

        [RelayCommand]
        private async Task CallAsync()
        {
            await Shell.Current.GoToAsync($"VoiceCall?peerId={PeerId}&peerName={Uri.EscapeDataString(DisplayName)}");
        }

        [RelayCommand]
        private async Task VideoCallAsync()
        {
            await Shell.Current.GoToAsync($"VideoCall?peerId={PeerId}&peerName={Uri.EscapeDataString(DisplayName)}");
        }

        [RelayCommand]
        private async Task BlockAsync()
        {
            var action = IsBlocked ? "Unblock" : "Block";
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                action, $"Are you sure you want to {action.ToLower()} this user?", action, "Cancel");
            if (!confirm) return;

            try
            {
                if (IsBlocked)
                    await _apiClient.DeleteVoidAsync($"/api/users/{PeerId}/block");
                else
                    await _apiClient.PostAsync<object>($"/api/users/{PeerId}/block", new { });
                IsBlocked = !IsBlocked;
                OnPropertyChanged(nameof(BlockLabel));
            }
            catch { }
        }

        [RelayCommand]
        private async Task ReportAsync()
        {
            var reason = await Shell.Current.CurrentPage.DisplayActionSheet(
                "Report this user", "Cancel", null,
                "Spam", "Fake account", "Inappropriate content", "Harassment", "Other");
            if (reason == null || reason == "Cancel") return;

            var reasonMap = new Dictionary<string, string>
            {
                { "Spam", "spam" }, { "Fake account", "fake" },
                { "Inappropriate content", "inappropriate" },
                { "Harassment", "harassment" }, { "Other", "other" },
            };

            if (reasonMap.TryGetValue(reason, out var reasonCode))
            {
                try { await _apiClient.PostAsync<object>($"/api/users/{PeerId}/report", new { reason = reasonCode }); } catch { }
                await Shell.Current.CurrentPage.DisplayAlert("Reported", "Thank you for your report.", "OK");
            }
        }

        private class ProfileResponse
        {
            public string DisplayName { get; set; } = string.Empty;
            public string PhoneNumber { get; set; } = string.Empty;
            public string? About { get; set; }
            public string? AvatarUrl { get; set; }
            public DateTime? LastSeenAt { get; set; }
        }
    }
}
