using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    public partial class StarredMessagesViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<ChatMessage> StarredMessages { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public StarredMessagesViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetDataAsync<StarredMessagesResponse>("/api/messages/starred");
                if (response?.Messages != null)
                {
                    StarredMessages = new ObservableCollection<ChatMessage>(
                        response.Messages.Select(m => new ChatMessage
                        {
                            Id = m.MessageId,
                            SenderId = m.SenderId,
                            DecryptedText = "[Encrypted — tap to decrypt]",
                            Timestamp = m.ServerTimestamp,
                            IsStarred = true,
                            SenderName = m.SenderId,
                        }));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Starred] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task UnstarAsync(ChatMessage message)
        {
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/messages/{message.Id}/star");
                StarredMessages.Remove(message);
            }
            catch { }
        }

        private class StarredMessagesResponse
        {
            public List<StarredMessageDto> Messages { get; set; } = new();
        }

        private class StarredMessageDto
        {
            public string MessageId { get; set; } = string.Empty;
            public string SenderId { get; set; } = string.Empty;
            public string Ciphertext { get; set; } = string.Empty;
            public DateTime ServerTimestamp { get; set; }
            public DateTime StarredAt { get; set; }
        }
    }
}
