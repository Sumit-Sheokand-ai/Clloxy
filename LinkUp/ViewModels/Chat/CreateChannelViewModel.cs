using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    public partial class CreateChannelViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty] public partial string Name { get; set; } = string.Empty;
        [ObservableProperty] public partial string Description { get; set; } = string.Empty;
        [ObservableProperty] public partial bool IsBusy { get; set; }

        public CreateChannelViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task CreateAsync()
        {
            if (string.IsNullOrWhiteSpace(Name)) return;
            IsBusy = true;
            try
            {
                var response = await _apiClient.PostDataAsync<CreateChannelResponse>("/api/channels", new
                {
                    name = Name,
                    description = string.IsNullOrWhiteSpace(Description) ? null : Description,
                });
                if (response?.ChannelId != null)
                    await Shell.Current.GoToAsync($"..?ChannelId={response.ChannelId}");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
            finally { IsBusy = false; }
        }

        private class CreateChannelResponse
        {
            public string? ChannelId { get; set; }
        }
    }
}
