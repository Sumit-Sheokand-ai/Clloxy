using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Group
{
    [QueryProperty(nameof(CommunityId), "CommunityId")]
    public partial class CommunityInfoViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private string? _inviteToken;

        [ObservableProperty] public partial string CommunityId { get; set; } = string.Empty;
        [ObservableProperty] public partial string Name { get; set; } = string.Empty;
        [ObservableProperty] public partial string? Description { get; set; }
        [ObservableProperty] public partial bool IsAdmin { get; set; }
        [ObservableProperty] public partial ObservableCollection<CommunityGroupItem> Groups { get; set; } = new();

        public CommunityInfoViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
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

                var myMember = info.Members.FirstOrDefault(m => m.Role == "ADMIN");
                IsAdmin = myMember != null;

                Groups = new ObservableCollection<CommunityGroupItem>(
                    info.Groups.Select(g => new CommunityGroupItem { GroupId = g.GroupId, Name = g.Name }));
            }
            catch { }
        }

        [RelayCommand]
        private async Task ShareInviteAsync()
        {
            if (_inviteToken == null) return;
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "Join my community on LinkUp",
                Text = $"Join {Name} on LinkUp: linkup://community/join/{_inviteToken}",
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
        private class MemberDto { public string Role { get; set; } = "MEMBER"; }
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
