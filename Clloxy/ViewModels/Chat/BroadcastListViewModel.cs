using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    public partial class BroadcastListViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<BroadcastListItem> BroadcastLists { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public BroadcastListViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetDataAsync<BroadcastListResponse>("/api/broadcast");
                if (response?.Lists != null)
                {
                    BroadcastLists = new ObservableCollection<BroadcastListItem>(
                        response.Lists.Select(l => new BroadcastListItem
                        {
                            Id = l.Id,
                            Name = l.Name,
                            RecipientCount = l.RecipientCount,
                        }));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Broadcast] Load error: {ex.Message}");
            }
            finally { IsLoading = false; }
        }

        [RelayCommand]
        private async Task CreateNewAsync()
        {
            var name = await Shell.Current.CurrentPage.DisplayPromptAsync(
                "New Broadcast List", "Enter a name for the list", "Create", "Cancel");
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                var response = await _apiClient.PostDataAsync<CreateResponse>("/api/broadcast", new
                {
                    name,
                    recipientIds = new string[] { },
                });
                if (response?.BroadcastId != null)
                    await LoadAsync();
            }
            catch { }
        }

        [RelayCommand]
        private async Task DeleteAsync(BroadcastListItem item)
        {
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                "Delete List", $"Delete \"{item.Name}\"?", "Delete", "Cancel");
            if (!confirm) return;
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/broadcast/{item.Id}");
                BroadcastLists.Remove(item);
            }
            catch { }
        }

        public class BroadcastListItem
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public int RecipientCount { get; set; }
        }

        private class BroadcastListResponse
        {
            public List<BroadcastDto> Lists { get; set; } = new();
        }

        private class BroadcastDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public int RecipientCount { get; set; }
        }

        private class CreateResponse
        {
            public string? BroadcastId { get; set; }
        }
    }
}
