using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Database;
using LinkUp.Database.Models;
using LinkUp.Models;
using LinkUp.Services;

namespace LinkUp.ViewModels.Chat
{
    public partial class ConversationListViewModel : ObservableObject
    {
        private readonly MessagingService _messagingService;
        private readonly LocalDatabase _db;

        private ObservableCollection<Conversation> _allConversations = new();
        private CancellationTokenSource? _searchDebounce;

        [ObservableProperty]
        public partial ObservableCollection<Conversation> Conversations { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        private string _searchQuery = string.Empty;
        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                if (SetProperty(ref _searchQuery, value))
                    DebounceSearch();
            }
        }

        public ConversationListViewModel(MessagingService messagingService, LocalDatabase db)
        {
            _messagingService = messagingService;
            _db = db;
            Conversations = new ObservableCollection<Conversation>();
            _messagingService.MessageReceived += OnMessageReceived;
        }

        private void DebounceSearch()
        {
            _searchDebounce?.Cancel();
            _searchDebounce = new CancellationTokenSource();
            var token = _searchDebounce.Token;

            Task.Delay(400, token).ContinueWith(_ =>
            {
                if (token.IsCancellationRequested) return;
                MainThread.BeginInvokeOnMainThread(ApplySearch);
            }, TaskScheduler.Default);
        }

        private void ApplySearch()
        {
            if (string.IsNullOrWhiteSpace(SearchQuery))
            {
                Conversations = new ObservableCollection<Conversation>(_allConversations);
            }
            else
            {
                var q = SearchQuery.Trim().ToLowerInvariant();
                var filtered = _allConversations.Where(c =>
                    c.PeerDisplayName?.Contains(q, StringComparison.OrdinalIgnoreCase) == true ||
                    c.LastMessagePreview?.Contains(q, StringComparison.OrdinalIgnoreCase) == true);
                Conversations = new ObservableCollection<Conversation>(filtered);
            }
        }

        [RelayCommand]
        private async Task LoadConversationsAsync()
        {
            IsLoading = true;
            try
            {
                var conn = await _db.GetConnectionAsync();
                var localConvs = await conn.Table<LocalConversation>()
                    .OrderByDescending(c => c.LastMessageAt)
                    .ToListAsync();

                var convs = localConvs.Select(c => new Conversation
                {
                    Id = c.Id,
                    PeerId = c.Id,
                    PeerDisplayName = c.DisplayName,
                    PeerAvatarUrl = c.AvatarUrl,
                    LastMessageAt = c.LastMessageAt,
                    UnreadCount = c.UnreadCount,
                    IsGroup = c.IsGroup,
                });

                _allConversations = new ObservableCollection<Conversation>(convs);
                ApplySearch();
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task OpenChatAsync(Conversation conversation)
        {
            await Shell.Current.GoToAsync($"Chat?peerId={conversation.PeerId}&peerName={Uri.EscapeDataString(conversation.PeerDisplayName)}");
        }

        private void OnMessageReceived(ChatMessage message)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var existing = _allConversations.FirstOrDefault(c => c.Id == message.ConversationId);
                if (existing != null)
                {
                    existing.LastMessagePreview = message.Type == MessageType.Text ? message.DecryptedText : "[Voice Note]";
                    existing.LastMessageAt = message.Timestamp;
                    if (!message.IsSentByMe) existing.UnreadCount++;
                    var idx = _allConversations.IndexOf(existing);
                    _allConversations.Move(idx, 0);
                }
                else
                {
                    _allConversations.Insert(0, new Conversation
                    {
                        Id = message.ConversationId,
                        PeerId = message.SenderId,
                        PeerDisplayName = message.SenderId,
                        LastMessagePreview = message.DecryptedText,
                        LastMessageAt = message.Timestamp,
                        UnreadCount = 1,
                    });
                }
                ApplySearch();
            });
        }
    }
}
