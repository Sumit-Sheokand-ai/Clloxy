using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Database.Repositories;
using Clloxy.Models;

namespace Clloxy.ViewModels.Chat
{
    [QueryProperty(nameof(ConversationId), "conversationId")]
    public partial class InChatSearchViewModel : ObservableObject
    {
        private readonly MessageRepository _messageRepo;
        private CancellationTokenSource? _debounce;

        [ObservableProperty]
        public partial string ConversationId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SearchQuery { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsSearching { get; set; }

        public ObservableCollection<ChatMessage> Results { get; } = new();

        public InChatSearchViewModel(MessageRepository messageRepo)
        {
            _messageRepo = messageRepo;
        }

        partial void OnSearchQueryChanged(string value)
        {
            _debounce?.Cancel();
            _debounce = new CancellationTokenSource();
            var token = _debounce.Token;

            Task.Delay(300, token).ContinueWith(async t =>
            {
                if (t.IsCanceled) return;
                await SearchAsync(value);
            }, TaskScheduler.Current);
        }

        private async Task SearchAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                MainThread.BeginInvokeOnMainThread(() => Results.Clear());
                return;
            }

            IsSearching = true;
            try
            {
                var localMessages = await _messageRepo.GetByConversationAsync(ConversationId);
                var matches = localMessages
                    .Where(m => !string.IsNullOrEmpty(m.Type) && m.Type == "text")
                    .OrderByDescending(m => m.Timestamp)
                    .Take(50)
                    .Select(m => new ChatMessage
                    {
                        Id = m.Id,
                        ConversationId = m.ConversationId,
                        SenderId = m.SenderId,
                        IsSentByMe = m.IsSentByMe,
                        DecryptedText = m.IsSentByMe ? "[Your message]" : "[Encrypted]",
                        Timestamp = m.Timestamp,
                        Type = MessageType.Text,
                    });

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    Results.Clear();
                    foreach (var m in matches)
                        Results.Add(m);
                });
            }
            finally
            {
                IsSearching = false;
            }
        }

        [RelayCommand]
        private async Task JumpToMessageAsync(ChatMessage message)
        {
            // Navigate back and signal the chat page to scroll to this message
            await Shell.Current.GoToAsync("..");
        }
    }
}
