using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    public partial class ChannelListViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty] public partial ObservableCollection<ChannelItem> Channels { get; set; } = new();
        [ObservableProperty] public partial bool IsFollowingTab { get; set; } = true;
        [ObservableProperty] public partial bool IsDiscoverTab { get; set; }
        [ObservableProperty] public partial string EmptyMessage { get; set; } = "No channels followed yet";

        public ChannelListViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync() => await LoadFollowingAsync();

        [RelayCommand]
        private async Task ShowFollowingAsync()
        {
            IsFollowingTab = true;
            IsDiscoverTab = false;
            EmptyMessage = "No channels followed yet";
            await LoadFollowingAsync();
        }

        [RelayCommand]
        private async Task ShowDiscoverAsync()
        {
            IsFollowingTab = false;
            IsDiscoverTab = true;
            EmptyMessage = "No channels available";
            await LoadDiscoverAsync();
        }

        private async Task LoadFollowingAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<ChannelListResponse>("/api/channels?type=following");
                Channels = new ObservableCollection<ChannelItem>(
                    response?.Channels?.Select(c => new ChannelItem
                    {
                        Id = c.Id, Name = c.Name, Description = c.Description,
                        FollowerCount = c.FollowerCount, IsFollowing = true,
                    }) ?? Enumerable.Empty<ChannelItem>());
            }
            catch { }
        }

        private async Task LoadDiscoverAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<DiscoverChannelListResponse>("/api/channels");
                Channels = new ObservableCollection<ChannelItem>(
                    response?.Channels?.Select(c => new ChannelItem
                    {
                        Id = c.Id, Name = c.Name, Description = c.Description,
                        FollowerCount = c.FollowerCount, IsFollowing = c.IsFollowing,
                    }) ?? Enumerable.Empty<ChannelItem>());
            }
            catch { }
        }

        [RelayCommand]
        private async Task OpenChannelAsync(ChannelItem channel)
        {
            await Shell.Current.GoToAsync($"ChannelPage?ChannelId={channel.Id}");
        }

        [RelayCommand]
        private async Task ToggleFollowAsync(ChannelItem channel)
        {
            try
            {
                if (channel.IsFollowing)
                    await _apiClient.DeleteVoidAsync($"/api/channels/{channel.Id}/follow");
                else
                    await _apiClient.PostAsync<object>($"/api/channels/{channel.Id}/follow", new { });
                channel.IsFollowing = !channel.IsFollowing;
            }
            catch { }
        }

        [RelayCommand]
        private async Task CreateChannelAsync()
        {
            await Shell.Current.GoToAsync("CreateChannel");
        }

        private class ChannelListResponse
        {
            public List<ChannelDto> Channels { get; set; } = new();
        }
        private class DiscoverChannelListResponse
        {
            public List<DiscoverChannelDto> Channels { get; set; } = new();
        }
        private class ChannelDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string? Description { get; set; }
            public int FollowerCount { get; set; }
        }
        private class DiscoverChannelDto : ChannelDto
        {
            public bool IsFollowing { get; set; }
        }
    }

    public partial class ChannelItem : ObservableObject
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int FollowerCount { get; set; }
        [ObservableProperty] public partial bool IsFollowing { get; set; }
        public string FollowerCountText => $"{FollowerCount:N0} followers";
        public string FollowButtonText => IsFollowing ? "Following" : "Follow";
    }
}
