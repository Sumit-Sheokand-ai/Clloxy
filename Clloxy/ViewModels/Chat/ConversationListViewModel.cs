using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    public partial class ConversationListViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly WebSocketService _wsService;
        private readonly ChatLockService _chatLockService;

        [ObservableProperty]
        public partial bool IsConnected { get; set; } = true;

        [ObservableProperty]
        public partial ObservableCollection<Conversation> Conversations { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<Conversation> PinnedConversations { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<Conversation> ActiveConversations { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<Conversation> ArchivedConversations { get; set; } = new();

        [ObservableProperty]
        public partial string SearchQuery { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial bool ShowArchived { get; set; }

        [ObservableProperty]
        public partial bool HasLockedChats { get; set; }

        private List<Conversation> _allConversations = new();

        public ConversationListViewModel(IApiClient apiClient, WebSocketService wsService, ChatLockService chatLockService)
        {
            _apiClient = apiClient;
            _wsService = wsService;
            _chatLockService = chatLockService;
            _wsService.ConnectionStatusChanged += connected =>
                MainThread.BeginInvokeOnMainThread(() => IsConnected = connected);
        }

        [RelayCommand]
        public async Task LoadConversationsAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetDataAsync<ConversationListResponse>("/api/conversations");
                if (response?.Conversations != null)
                {
                    _allConversations = response.Conversations;
                    ApplyFilter();
                }
                var lockedIds = await _chatLockService.GetLockedChatIdsAsync();
                HasLockedChats = lockedIds.Count > 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConvList] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnSearchQueryChanged(string value) => ApplyFilter();

        private void ApplyFilter()
        {
            var filtered = string.IsNullOrWhiteSpace(SearchQuery)
                ? _allConversations
                : _allConversations.Where(c =>
                    c.PeerDisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));

            var list = filtered.ToList();
            PinnedConversations = new ObservableCollection<Conversation>(
                list.Where(c => c.IsPinned).OrderByDescending(c => c.LastMessageAt));
            ActiveConversations = new ObservableCollection<Conversation>(
                list.Where(c => !c.IsPinned && !c.IsArchived).OrderByDescending(c => c.LastMessageAt));
            ArchivedConversations = new ObservableCollection<Conversation>(
                list.Where(c => c.IsArchived).OrderByDescending(c => c.LastMessageAt));

            // Combined list for simple view
            Conversations = new ObservableCollection<Conversation>(
                PinnedConversations.Concat(ActiveConversations));
        }

        [RelayCommand]
        private async Task OpenChatAsync(Conversation conversation)
        {
            if (conversation.IsGroup)
                await Shell.Current.GoToAsync($"GroupChat?GroupId={conversation.PeerId}&GroupName={Uri.EscapeDataString(conversation.PeerDisplayName)}");
            else
                await Shell.Current.GoToAsync($"ChatPage?peerId={conversation.PeerId}&peerName={Uri.EscapeDataString(conversation.PeerDisplayName)}");
        }

        [RelayCommand]
        private async Task PinConversationAsync(Conversation conversation)
        {
            try
            {
                await _apiClient.PutVoidAsync(
                    $"/api/conversations/{conversation.PeerId}/settings",
                    new { pin = !conversation.IsPinned });
                conversation.IsPinned = !conversation.IsPinned;
                ApplyFilter();
            }
            catch { }
        }

        [RelayCommand]
        private async Task ArchiveConversationAsync(Conversation conversation)
        {
            try
            {
                await _apiClient.PutVoidAsync(
                    $"/api/conversations/{conversation.PeerId}/settings",
                    new { archive = !conversation.IsArchived });
                conversation.IsArchived = !conversation.IsArchived;
                ApplyFilter();
            }
            catch { }
        }

        [RelayCommand]
        private async Task MuteConversationAsync(Conversation conversation)
        {
            try
            {
                var muteUntil = conversation.IsMuted
                    ? null
                    : DateTime.UtcNow.AddDays(7).ToString("o");

                await _apiClient.PutVoidAsync(
                    $"/api/conversations/{conversation.PeerId}/settings",
                    new { muteUntil });
                conversation.IsMuted = !conversation.IsMuted;
                ApplyFilter();
            }
            catch { }
        }

        [RelayCommand]
        private async Task ShowArchivedAsync()
        {
            ShowArchived = !ShowArchived;
        }

        [RelayCommand]
        private async Task GoToNewChatAsync()
        {
            // Navigate to contact discovery/new chat page
            await Task.CompletedTask;
        }

        [RelayCommand]
        private async Task GoToBroadcastListAsync()
        {
            await Shell.Current.GoToAsync("BroadcastList");
        }

        [RelayCommand]
        private async Task GoToStarredMessagesAsync()
        {
            await Shell.Current.GoToAsync("StarredMessages");
        }

        [RelayCommand]
        private async Task OpenGlobalSearchAsync()
        {
            await Shell.Current.GoToAsync("GlobalSearch");
        }

        [RelayCommand]
        private async Task RefreshAsync()
        {
            await LoadConversationsAsync();
        }

        [RelayCommand]
        private async Task GoToNewChatAsync2()
        {
            await Shell.Current.GoToAsync("NewChat");
        }

        [RelayCommand]
        private async Task UnlockChats()
        {
            var unlocked = await _chatLockService.UnlockAsync();
            if (unlocked)
                await Shell.Current.GoToAsync("LockedChats");
        }

        private class ConversationListResponse
        {
            public List<Conversation> Conversations { get; set; } = new();
        }
    }
}
