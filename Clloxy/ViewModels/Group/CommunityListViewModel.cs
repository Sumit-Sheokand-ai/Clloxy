using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group
{
    public partial class CommunityListViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<CommunityItem> Communities { get; set; } = new();

        public CommunityListViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<CommunitiesResponse>("/api/communities");
                Communities = new ObservableCollection<CommunityItem>(
                    response?.Communities?.Select(c => new CommunityItem
                    {
                        Id = c.Id, Name = c.Name, Description = c.Description, Role = c.Role,
                    }) ?? Enumerable.Empty<CommunityItem>());
            }
            catch { }
        }

        [RelayCommand]
        private async Task OpenCommunityAsync(CommunityItem community)
        {
            await Shell.Current.GoToAsync($"CommunityInfo?CommunityId={community.Id}");
        }

        [RelayCommand]
        private async Task CreateCommunityAsync()
        {
            await Shell.Current.GoToAsync("CreateCommunity");
        }

        private class CommunitiesResponse
        {
            public List<CommunityDto> Communities { get; set; } = new();
        }
        private class CommunityDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string? Description { get; set; }
            public string Role { get; set; } = "MEMBER";
        }
    }

    public class CommunityItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Role { get; set; } = "MEMBER";
    }
}
