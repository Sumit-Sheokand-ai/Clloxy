using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    public partial class UpdatesViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<UserStatus> StatusUpdates { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<ChannelSummaryDto> FollowedChannels { get; set; } = new();

        [ObservableProperty]
        public partial int SelectedTab { get; set; } // 0 = Status, 1 = Channels

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        public bool IsStatusTabVisible => SelectedTab == 0;
        public bool IsChannelsTabVisible => SelectedTab == 1;

        public UpdatesViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        partial void OnSelectedTabChanged(int value)
        {
            OnPropertyChanged(nameof(IsStatusTabVisible));
            OnPropertyChanged(nameof(IsChannelsTabVisible));
        }

        public async Task LoadAsync()
        {
            IsLoading = true;
            ErrorMessage = null;
            try
            {
                var statuses = await _apiClient.GetDataAsync<List<UserStatus>>("/api/status");
                var channels = await _apiClient.GetDataAsync<List<ChannelSummaryDto>>("/api/channels/following");
                StatusUpdates = new ObservableCollection<UserStatus>(statuses ?? []);
                FollowedChannels = new ObservableCollection<ChannelSummaryDto>(channels ?? []);
            }
            catch (Exception ex)
            {
                ErrorMessage = "Failed to load updates.";
                System.Diagnostics.Debug.WriteLine($"UpdatesViewModel.LoadAsync: {ex}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void SelectTab(int tab) => SelectedTab = tab;

        [RelayCommand]
        private async Task ViewStatus(string userId) =>
            await Shell.Current.GoToAsync($"StatusViewer?userId={userId}");

        [RelayCommand]
        private async Task ComposeStatus() =>
            await Shell.Current.GoToAsync("StatusCompose");

        [RelayCommand]
        private async Task OpenChannel(ChannelSummaryDto channel) =>
            await Shell.Current.GoToAsync($"ChannelPage?ChannelId={channel.Id}");
    }
}
