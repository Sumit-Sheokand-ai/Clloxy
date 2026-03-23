using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Group
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    public partial class GroupInfoViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial string GroupId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string GroupName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string? Description { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<GroupMember> Members { get; set; } = new();

        [ObservableProperty]
        public partial bool IsAdmin { get; set; }

        [ObservableProperty]
        public partial string? InviteToken { get; set; }

        // Phase 4: group permissions
        [ObservableProperty] public partial string SendPermission { get; set; } = "ALL";
        [ObservableProperty] public partial string EditInfoPermission { get; set; } = "ALL";

        public IReadOnlyList<string> PermissionOptions { get; } = new[] { "ALL", "ADMINS_ONLY" };

        public string GroupInitials => string.Concat(GroupName.Split(' ').Select(w => w.FirstOrDefault()).Take(2)).ToUpper();
        public string MemberCountText => $"{Members.Count} members";

        public GroupInfoViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            try
            {
                var info = await _apiClient.GetDataAsync<GroupInfoResponse>($"/api/groups/{GroupId}");
                if (info != null)
                {
                    GroupName = info.Name;
                    Description = info.Description ?? "No description";
                    Members = new ObservableCollection<GroupMember>(
                        info.Members.Select(m => new GroupMember
                        {
                            UserId = m.UserId,
                            DisplayName = m.DisplayName,
                            AvatarUrl = m.AvatarUrl,
                            Role = m.Role,
                        }));
                    OnPropertyChanged(nameof(GroupInitials));
                    OnPropertyChanged(nameof(MemberCountText));
                    SendPermission = info.SendMessagesRestriction ?? "ALL";
                    EditInfoPermission = info.EditInfoRestriction ?? "ALL";
                    RequiresApproval = info.RequiresApproval;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GroupInfo] Load error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task UpdatePermissionsAsync()
        {
            if (!IsAdmin) return;
            try
            {
                await _apiClient.PutVoidAsync($"/api/groups/{GroupId}/permissions", new
                {
                    sendMessagesRestriction = SendPermission,
                    editInfoRestriction = EditInfoPermission,
                });
            }
            catch (Exception ex)
            {
                await Shell.Current.CurrentPage.DisplayAlert("Error", ex.Message, "OK");
            }
        }

        [RelayCommand]
        private async Task PromoteMemberAsync(string userId)
        {
            if (!IsAdmin) return;
            try
            {
                await _apiClient.PostVoidAsync($"/api/groups/{GroupId}/members/{userId}/promote", new { });
                var member = Members.FirstOrDefault(m => m.UserId == userId);
                if (member != null) member.Role = "ADMIN";
            }
            catch { }
        }

        [RelayCommand]
        private async Task RemoveMemberAsync(string userId)
        {
            if (!IsAdmin) return;
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                "Remove Member", "Remove this member from the group?", "Remove", "Cancel");
            if (!confirm) return;
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/groups/{GroupId}/members/{userId}");
                var member = Members.FirstOrDefault(m => m.UserId == userId);
                if (member != null) Members.Remove(member);
            }
            catch { }
        }

        [RelayCommand]
        private async Task ShareInviteAsync()
        {
            try
            {
                var response = await _apiClient.PostDataAsync<InviteTokenResponse>(
                    $"/api/groups/{GroupId}/invite-link", new { });
                if (response?.InviteToken != null)
                {
                    InviteToken = response.InviteToken;
                    await Share.Default.RequestAsync(new ShareTextRequest
                    {
                        Title = "Join my group on Clloxy",
                        Text = $"Join {GroupName} on Clloxy using invite token: {response.InviteToken}",
                    });
                }
            }
            catch { }
        }

        [RelayCommand]
        private async Task RevokeInviteAsync()
        {
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                "Revoke Link", "This will invalidate the current invite link.", "Revoke", "Cancel");
            if (!confirm) return;
            try { await _apiClient.DeleteVoidAsync($"/api/groups/{GroupId}/invite-link"); } catch { }
        }

        // Phase G3: join approval toggle
        [ObservableProperty] public partial bool RequiresApproval { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<JoinRequestItem> PendingRequests { get; set; } = new();

        [RelayCommand]
        private async Task ToggleRequiresApprovalAsync()
        {
            if (!IsAdmin) return;
            try
            {
                await _apiClient.PutVoidAsync($"/api/groups/{GroupId}/permissions", new
                {
                    requiresApproval = RequiresApproval,
                });
            }
            catch { }
        }

        [RelayCommand]
        private async Task LoadJoinRequestsAsync()
        {
            if (!IsAdmin) return;
            try
            {
                var response = await _apiClient.GetDataAsync<JoinRequestsResponse>(
                    $"/api/groups/{GroupId}/join-requests");
                if (response?.Requests != null)
                    PendingRequests = new ObservableCollection<JoinRequestItem>(response.Requests);
            }
            catch { }
        }

        [RelayCommand]
        private async Task ApproveRequestAsync(string userId)
        {
            try
            {
                await _apiClient.PostVoidAsync($"/api/groups/{GroupId}/join-requests/{userId}/approve", new { });
                var item = PendingRequests.FirstOrDefault(r => r.UserId == userId);
                if (item != null) PendingRequests.Remove(item);
            }
            catch { }
        }

        [RelayCommand]
        private async Task RejectRequestAsync(string userId)
        {
            try
            {
                await _apiClient.DeleteVoidAsync($"/api/groups/{GroupId}/join-requests/{userId}");
                var item = PendingRequests.FirstOrDefault(r => r.UserId == userId);
                if (item != null) PendingRequests.Remove(item);
            }
            catch { }
        }

        [RelayCommand]
        private async Task LeaveGroupAsync()
        {
            var confirm = await Shell.Current.CurrentPage.DisplayAlert(
                "Leave Group", "Are you sure you want to leave this group?", "Leave", "Cancel");
            if (!confirm) return;
            try
            {
                await _apiClient.PostAsync<object>($"/api/groups/{GroupId}/leave", new { });
                await Shell.Current.GoToAsync("../..");
            }
            catch { }
        }

        private class GroupInfoResponse
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string? Description { get; set; }
            public List<MemberDto> Members { get; set; } = new();
            public string? SendMessagesRestriction { get; set; }
            public string? EditInfoRestriction { get; set; }
            public bool RequiresApproval { get; set; }
        }

        public class JoinRequestItem
        {
            public string UserId { get; set; } = string.Empty;
            public string RequestedAt { get; set; } = string.Empty;
        }

        private class JoinRequestsResponse
        {
            public List<JoinRequestItem> Requests { get; set; } = new();
        }

        private class MemberDto
        {
            public string UserId { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string? AvatarUrl { get; set; }
            public string Role { get; set; } = "MEMBER";
        }

        private class InviteTokenResponse
        {
            public string? InviteToken { get; set; }
        }
    }
}
