using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    public partial class GroupMessageHistoryViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial bool HistoryEnabled { get; set; } = true;

        [ObservableProperty]
        public partial int SelectedCount { get; set; } = 25;

        public List<int> HistoryOptions { get; } = new() { 0, 25, 50, 100 };

        [ObservableProperty]
        public partial string? GroupId { get; set; }

        public GroupMessageHistoryViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task Save()
        {
            // Settings are local-only for now; future: persist to server
            await Shell.Current.GoToAsync("..");
        }
    }
}
