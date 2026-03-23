using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    [QueryProperty(nameof(ChannelId), "ChannelId")]
    public partial class ChannelViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly MessagingService _messaging;

        [ObservableProperty] public partial string ChannelId { get; set; } = string.Empty;
        [ObservableProperty] public partial string ChannelName { get; set; } = string.Empty;
        [ObservableProperty] public partial bool IsOwner { get; set; }
        [ObservableProperty] public partial string DraftText { get; set; } = string.Empty;
        [ObservableProperty] public partial ObservableCollection<ChannelPost> Posts { get; set; } = new();

        public ChannelViewModel(IApiClient apiClient, MessagingService messaging)
        {
            _apiClient = apiClient;
            _messaging = messaging;
        }

        public async Task LoadAsync()
        {
            try
            {
                var info = await _apiClient.GetDataAsync<ChannelInfoResponse>($"/api/channels/{ChannelId}");
                if (info != null)
                {
                    ChannelName = info.Name;
                    IsOwner = info.IsOwner;
                }

                var postsResp = await _apiClient.GetDataAsync<ChannelPostsResponse>($"/api/channels/{ChannelId}/posts");
                if (postsResp?.Posts != null)
                {
                    Posts = new ObservableCollection<ChannelPost>(
                        postsResp.Posts.Select(p => new ChannelPost
                        {
                            Id = p.Id,
                            DecryptedText = $"[Encrypted — {p.ContentType}]", // Decrypt via Signal
                            ServerTimestamp = p.ServerTimestamp,
                        }));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Channel] Load error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task ReactAsync(ChannelPost post)
        {
            if (string.IsNullOrEmpty(ChannelId) || string.IsNullOrEmpty(post.Id)) return;
            try
            {
                await _apiClient.PostVoidAsync(
                    $"/api/channels/{ChannelId}/posts/{post.Id}/reactions",
                    new { emoji = "👍" });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Channel] React error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task SendPostAsync()
        {
            if (string.IsNullOrWhiteSpace(DraftText)) return;
            try
            {
                // Encrypt via AES-256-GCM (placeholder — use Signal for group key distribution)
                var ciphertextBase64 = Convert.ToBase64String(
                    System.Text.Encoding.UTF8.GetBytes(DraftText));

                await _apiClient.PostAsync<object>($"/api/channels/{ChannelId}/posts", new
                {
                    ciphertext = ciphertextBase64,
                    contentType = "text",
                });
                DraftText = string.Empty;
                await LoadAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Channel] Post error: {ex.Message}");
            }
        }

        private class ChannelInfoResponse
        {
            public string Name { get; set; } = string.Empty;
            public bool IsOwner { get; set; }
        }
        private class ChannelPostsResponse
        {
            public List<PostDto> Posts { get; set; } = new();
        }
        private class PostDto
        {
            public string Id { get; set; } = string.Empty;
            public string ContentType { get; set; } = "text";
            public DateTime ServerTimestamp { get; set; }
        }
    }

    public class ChannelPost
    {
        public string Id { get; set; } = string.Empty;
        public string DecryptedText { get; set; } = string.Empty;
        public DateTime ServerTimestamp { get; set; }
    }
}
