using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;
using System.Collections.ObjectModel;

namespace Clloxy.ViewModels.Group
{
    public partial class GroupListViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        private ObservableCollection<GroupSummary> _allGroups = [];
        private CancellationTokenSource? _searchDebounce;

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasGroups))]
        public partial ObservableCollection<GroupSummary> Groups { get; set; }

        public bool HasGroups => Groups.Count > 0;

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

        public GroupListViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
            Groups = new ObservableCollection<GroupSummary>();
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
                Groups = new ObservableCollection<GroupSummary>(_allGroups);
            }
            else
            {
                var q = SearchQuery.Trim().ToLowerInvariant();
                var filtered = _allGroups.Where(g =>
                    g.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) == true ||
                    g.LastMessage?.Contains(q, StringComparison.OrdinalIgnoreCase) == true);
                Groups = new ObservableCollection<GroupSummary>(filtered);
            }
            OnPropertyChanged(nameof(HasGroups));
        }

        [RelayCommand]
        private async Task LoadGroupsAsync()
        {
            IsLoading = true;
            try
            {
                var result = await _apiClient.GetAsync<List<GroupSummary>>("/api/groups");
                if (result.Success && result.Data != null)
                {
                    _allGroups = new ObservableCollection<GroupSummary>(result.Data);
                    ApplySearch();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GroupList] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task CreateGroupAsync()
        {
            await Shell.Current.GoToAsync("CreateGroupPage");
        }

        [RelayCommand]
        private async Task OpenGroupAsync(GroupSummary? group)
        {
            if (group == null) return;
            await Shell.Current.GoToAsync("GroupChatPage", new Dictionary<string, object>
            {
                { "GroupId", group.Id },
                { "GroupName", group.Name },
            });
        }
    }

    public class GroupSummary
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string? LastMessage { get; set; }
        public DateTime? LastMessageTime { get; set; }
    }
}
