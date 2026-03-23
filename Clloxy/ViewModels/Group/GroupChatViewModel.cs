using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services;
using Clloxy.Services.Abstractions;
using System.Collections.ObjectModel;

namespace Clloxy.ViewModels.Group
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    [QueryProperty(nameof(GroupName), "GroupName")]
    public partial class GroupChatViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly MessagingService _messaging;
        private readonly WebSocketService _wsService;
        private readonly IAuthService _authService;

        [ObservableProperty]
        public partial string GroupId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string GroupName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string DraftText { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsPeerTyping { get; set; }

        [ObservableProperty]
        public partial string TypingUsersText { get; set; } = string.Empty;

        [ObservableProperty]
        public partial ObservableCollection<ChatMessage> Messages { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial ChatMessage? ReplyToMessage { get; set; }

        [ObservableProperty]
        public partial ChatMessage? PinnedMessage { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<string> MentionSuggestions { get; set; } = new();

        [ObservableProperty]
        public partial bool IsConnected { get; set; } = true;

        private CancellationTokenSource? _typingDebounce;
        private readonly Dictionary<string, DateTime> _typingUsers = new();

        public GroupChatViewModel(
            IApiClient apiClient,
            MessagingService messaging,
            WebSocketService wsService,
            IAuthService authService)
        {
            _apiClient = apiClient;
            _messaging = messaging;
            _wsService = wsService;
            _authService = authService;

            _wsService.TypingUpdate += OnTypingUpdate;
            _wsService.ConnectionStatusChanged += connected =>
                MainThread.BeginInvokeOnMainThread(() => IsConnected = connected);
        }

        private void OnTypingUpdate(string userId, string? groupId, string status)
        {
            if (groupId != GroupId) return;
            if (userId == _authService.CurrentUserId) return;

            if (status == "start")
                _typingUsers[userId] = DateTime.UtcNow;
            else
                _typingUsers.Remove(userId);

            var activeTypers = _typingUsers
                .Where(kvp => DateTime.UtcNow - kvp.Value < TimeSpan.FromSeconds(5))
                .Select(kvp => kvp.Key)
                .ToList();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                IsPeerTyping = activeTypers.Count > 0;
                TypingUsersText = activeTypers.Count switch
                {
                    0 => string.Empty,
                    1 => $"{activeTypers[0]} is typing…",
                    2 => $"{activeTypers[0]} and {activeTypers[1]} are typing…",
                    _ => $"{activeTypers.Count} people are typing…",
                };
            });
        }

        public async Task LoadMessagesAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetDataAsync<GroupHistoryResponse>(
                    $"/api/messages/groups/{GroupId}/history?limit=50");
                if (response?.Messages != null)
                {
                    var rawMsgs = response.Messages
                        .OrderBy(m => m.ServerTimestamp)
                        .Select(m => new ChatMessage
                        {
                            Id = m.MessageId,
                            GroupId = GroupId,
                            SenderId = m.SenderId,
                            IsSentByMe = m.SenderId == _authService.CurrentUserId,
                            DecryptedText = "[Encrypted]",
                            Timestamp = m.ServerTimestamp,
                            Type = MessageType.Text,
                            Status = MessageStatus.Delivered,
                        });
                    Messages = new ObservableCollection<ChatMessage>(InjectDateSeparators(rawMsgs));
                }

                // Load pinned message
                try
                {
                    var pinned = await _apiClient.GetDataAsync<PinnedMessageResponse>(
                        $"/api/groups/{GroupId}/pinned");
                    if (pinned?.MessageId != null)
                    {
                        PinnedMessage = Messages.FirstOrDefault(m => m.Id == pinned.MessageId);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GroupChat] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnDraftTextChanged(string value)
        {
            NotifyTyping();
        }

        private void NotifyTyping()
        {
            _typingDebounce?.Cancel();
            _typingDebounce = new CancellationTokenSource();
            var token = _typingDebounce.Token;
            Task.Delay(3500, token).ContinueWith(_ => { }, TaskScheduler.Default);
        }

        [RelayCommand]
        private async Task SendMessageAsync()
        {
            var text = DraftText.Trim();
            if (string.IsNullOrEmpty(text)) return;

            DraftText = string.Empty;
            ErrorMessage = null;

            // Extract @mentions from text
            var mentions = ExtractMentions(text);

            // Optimistic UI
            var optimisticMsg = new ChatMessage
            {
                Id = Guid.NewGuid().ToString(),
                GroupId = GroupId,
                SenderId = _authService.CurrentUserId ?? string.Empty,
                IsSentByMe = true,
                DecryptedText = text,
                Timestamp = DateTime.UtcNow,
                Type = MessageType.Text,
                Status = MessageStatus.Sending,
                ReplyToId = ReplyToMessage?.Id,
                ReplyToPreview = ReplyToMessage?.DecryptedText,
                ReplyToSender = ReplyToMessage?.SenderName,
                Mentions = mentions,
            };
            Messages.Add(optimisticMsg);
            ReplyToMessage = null;

            try
            {
                // Send via WebSocket group:message:send
                await _wsService.SendGroupMessageAsync(
                    GroupId,
                    text,
                    replyToMessageId: optimisticMsg.ReplyToId,
                    mentions: mentions);

                optimisticMsg.Status = MessageStatus.Sent;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Send failed: {ex.Message}";
                optimisticMsg.Status = MessageStatus.Failed;
            }
        }

        private static List<string>? ExtractMentions(string text)
        {
            // Parse @userId patterns from text
            var mentions = new List<string>();
            var parts = text.Split('@');
            for (int i = 1; i < parts.Length; i++)
            {
                var idPart = parts[i].Split(' ')[0].Trim();
                if (Guid.TryParse(idPart, out _))
                    mentions.Add(idPart);
            }
            return mentions.Count > 0 ? mentions : null;
        }

        [RelayCommand]
        private void SetReply(ChatMessage message)
        {
            if (message.Type == MessageType.DateSeparator) return;
            ReplyToMessage = message;
        }

        [RelayCommand]
        private void CancelReply()
        {
            ReplyToMessage = null;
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

        [RelayCommand]
        private async Task CreatePollAsync()
        {
            await Shell.Current.GoToAsync($"CreatePoll?GroupId={GroupId}");
        }

        // Called by WebSocketService when a group message arrives
        public void OnGroupMessageReceived(ChatMessage message)
        {
            if (message.GroupId != GroupId) return;
            MainThread.BeginInvokeOnMainThread(() => Messages.Add(message));
        }

        [RelayCommand]
        private async Task DismissPinnedAsync()
        {
            PinnedMessage = null;
        }

        [RelayCommand]
        private async Task ShowContextMenuAsync(ChatMessage message)
        {
            if (message.Type == MessageType.DateSeparator) return;
            var options = new List<string> { "Reply", "Copy", "Forward" };
            if (message.IsSentByMe) options.Add("Delete");
            var action = await Shell.Current.CurrentPage.DisplayActionSheet(null, "Cancel", null, options.ToArray());
            switch (action)
            {
                case "Reply": SetReplyCommand.Execute(message); break;
                case "Copy": await Clipboard.Default.SetTextAsync(message.DecryptedText); break;
            }
        }

        private static IEnumerable<ChatMessage> InjectDateSeparators(IEnumerable<ChatMessage> messages)
        {
            DateTime? lastDate = null;
            foreach (var msg in messages)
            {
                var date = msg.Timestamp.Date;
                if (lastDate == null || date != lastDate.Value)
                {
                    lastDate = date;
                    yield return new ChatMessage
                    {
                        Id = $"sep_{date:yyyyMMdd}",
                        Type = MessageType.DateSeparator,
                        DecryptedText = date == DateTime.Today ? "Today"
                            : date == DateTime.Today.AddDays(-1) ? "Yesterday"
                            : date.ToString("MMMM d, yyyy"),
                        Timestamp = date,
                        IsSentByMe = false,
                    };
                }
                yield return msg;
            }
        }

        private class GroupHistoryResponse
        {
            public List<GroupMessageDto> Messages { get; set; } = new();
            public string? NextCursor { get; set; }
        }

        private class GroupMessageDto
        {
            public string MessageId { get; set; } = string.Empty;
            public string SenderId { get; set; } = string.Empty;
            public DateTime ServerTimestamp { get; set; }
        }

        private class PinnedMessageResponse
        {
            public string? MessageId { get; set; }
        }
    }
}
