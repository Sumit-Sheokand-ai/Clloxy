using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group
{
    [QueryProperty(nameof(CommunityId), "CommunityId")]
    public partial class CommunityInfoViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthService _authService;
        private string? _inviteToken;

        [ObservableProperty] public partial string CommunityId { get; set; } = string.Empty;
        [ObservableProperty] public partial string Name { get; set; } = string.Empty;
        [ObservableProperty] public partial string? Description { get; set; }
        [ObservableProperty] public partial bool IsAdmin { get; set; }
        [ObservableProperty] public partial ObservableCollection<CommunityGroupItem> Groups { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<CommunityEventDto> Events { get; set; } = new();

        public CommunityInfoViewModel(IApiClient apiClient, IAuthService authService)
        {
            _apiClient = apiClient;
            _authService = authService;
        }

        public async Task LoadAsync()
        {
            try
            {
                var info = await _apiClient.GetDataAsync<CommunityInfoResponse>($"/api/communities/{CommunityId}");
                if (info == null) return;
                Name = info.Name;
                Description = info.Description;
                _inviteToken = info.InviteToken;

                var currentUserId = _authService.CurrentUserId;
                var myMember = info.Members.FirstOrDefault(m => m.UserId == currentUserId && m.Role == "ADMIN");
                IsAdmin = myMember != null;

                Groups = new ObservableCollection<CommunityGroupItem>(
                    info.Groups.Select(g => new CommunityGroupItem { GroupId = g.GroupId, Name = g.Name }));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"CommunityInfoViewModel.LoadAsync: {ex}");
            }

            await LoadEventsAsync(CommunityId);
        }

        public async Task LoadEventsAsync(string communityId)
        {
            try
            {
                var events = await _apiClient.GetDataAsync<List<CommunityEventDto>>(
                    $"/api/communities/{communityId}/events");
                Events = new ObservableCollection<CommunityEventDto>(events ?? []);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LoadEvents: {ex}");
            }
        }

        [RelayCommand]
        private async Task Rsvp(string eventId)
        {
            try
            {
                await _apiClient.PostVoidAsync($"/api/communities/{CommunityId}/events/{eventId}/rsvp",
                    new { response = "going" });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Rsvp: {ex}");
            }
        }

        [RelayCommand]
        private async Task ShareInviteAsync()
        {
            if (_inviteToken == null) return;
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "Join my community on Clloxy",
                Text = $"Join {Name} on Clloxy: linkup://community/join/{_inviteToken}",
            });
        }

        private class CommunityInfoResponse
        {
            public string Name { get; set; } = string.Empty;
            public string? Description { get; set; }
            public string? InviteToken { get; set; }
            public List<MemberDto> Members { get; set; } = new();
            public List<GroupDto> Groups { get; set; } = new();
        }
        private class MemberDto { public string UserId { get; set; } = string.Empty; public string Role { get; set; } = "MEMBER"; }
        private class GroupDto
        {
            public string GroupId { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
        }
    }

    public class CommunityGroupItem
    {
        public string GroupId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
