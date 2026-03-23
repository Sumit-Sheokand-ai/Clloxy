using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Channel;

public partial class StarredChannelPostItem : ObservableObject
{
    [ObservableProperty] string postId = string.Empty;
    [ObservableProperty] string channelId = string.Empty;
    [ObservableProperty] string channelName = string.Empty;
    [ObservableProperty] DateTime starredAt;
    [ObservableProperty] string contentType = "text";
}

public partial class StarredChannelUpdatesViewModel : ObservableObject
{
    private readonly IApiClient _api;
    private string _channelId = string.Empty;

    [ObservableProperty] bool isLoading;
    public ObservableCollection<StarredChannelPostItem> StarredPosts { get; } = new();

    public StarredChannelUpdatesViewModel(IApiClient api)
    {
        _api = api;
    }

    public void Initialize(string channelId, string channelName)
    {
        _channelId = channelId;
    }

    [RelayCommand]
    async Task Load()
    {
        if (string.IsNullOrEmpty(_channelId)) return;
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<StarredPostsResponse>($"/api/channels/{_channelId}/posts/starred");
            StarredPosts.Clear();
            if (result?.Posts is null) return;
            foreach (var p in result.Posts)
            {
                StarredPosts.Add(new StarredChannelPostItem
                {
                    PostId = p.Id,
                    ChannelId = _channelId,
                    StarredAt = p.StarredAt,
                    ContentType = p.ContentType,
                });
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task Unstar(string postId)
    {
        try
        {
            await _api.DeleteVoidAsync($"/api/channels/{_channelId}/posts/{postId}/star");
            var item = StarredPosts.FirstOrDefault(p => p.PostId == postId);
            if (item != null) StarredPosts.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private record StarredPostsResponse(List<StarredPostDto> Posts);
    private record StarredPostDto(string Id, string ContentType, DateTime StarredAt, DateTime ServerTimestamp);
}
