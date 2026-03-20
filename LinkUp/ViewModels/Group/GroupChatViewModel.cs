using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services;
using LinkUp.Services.Abstractions;
using System.Collections.ObjectModel;

namespace LinkUp.ViewModels.Group
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    [QueryProperty(nameof(GroupName), "GroupName")]
    public partial class GroupChatViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly MessagingService _messaging;

        [ObservableProperty]
        public partial string GroupId { get; set; }

        [ObservableProperty]
        public partial string GroupName { get; set; }

        [ObservableProperty]
        public partial string DraftText { get; set; }

        [ObservableProperty]
        public partial bool IsPeerTyping { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<GroupMessageItem> Messages { get; set; }

        private CancellationTokenSource? _typingDebounce;

        public GroupChatViewModel(IApiClient apiClient, MessagingService messaging)
        {
            _apiClient = apiClient;
            _messaging = messaging;
            GroupId = string.Empty;
            GroupName = string.Empty;
            DraftText = string.Empty;
            Messages = new ObservableCollection<GroupMessageItem>();
        }

        public async Task LoadMessagesAsync()
        {
            // TODO: load from local DB (encrypted group messages)
            await Task.CompletedTask;
        }

        // Typing signal with 3-4s trailing debounce
        private void NotifyTyping()
        {
            _typingDebounce?.Cancel();
            _typingDebounce = new CancellationTokenSource();
            var token = _typingDebounce.Token;
            Task.Delay(3500, token).ContinueWith(_ =>
            {
                if (token.IsCancellationRequested) return;
                // Typing stopped signal
            }, TaskScheduler.Default);
        }

        [RelayCommand]
        private async Task SendMessageAsync()
        {
            var text = DraftText.Trim();
            if (string.IsNullOrEmpty(text)) return;

            DraftText = string.Empty;

            // Optimistic UI
            Messages.Add(new GroupMessageItem
            {
                PlaintextPreview = text,
                SenderName = "You",
                Timestamp = DateTime.Now,
                IsOutgoing = true,
            });

            try
            {
                // TODO: encrypt with Signal Sender Key and send to group
                await _apiClient.PostAsync<object>($"/api/groups/{GroupId}/messages", new { ciphertext = text });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GroupChat] Send error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task RecordVoiceAsync()
        {
            // TODO: integrate AudioRecorderService
            await Task.CompletedTask;
        }

        [RelayCommand]
        private async Task GroupInfoAsync()
        {
            await Shell.Current.GoToAsync($"GroupInfoPage?GroupId={GroupId}");
        }
    }

    public class GroupMessageItem
    {
        public string PlaintextPreview { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public bool IsOutgoing { get; set; }
    }
}
