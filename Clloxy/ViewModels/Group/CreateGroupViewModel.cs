using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;
using System.Collections.ObjectModel;

namespace Clloxy.ViewModels.Group
{
    public partial class CreateGroupViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
        public partial string GroupName { get; set; }

        [ObservableProperty]
        public partial string MemberPhone { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial ObservableCollection<MemberEntry> SelectedMembers { get; set; }

        public CreateGroupViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
            GroupName = string.Empty;
            MemberPhone = string.Empty;
            SelectedMembers = new ObservableCollection<MemberEntry>();
        }

        private bool CanCreate => !IsLoading && !string.IsNullOrWhiteSpace(GroupName);

        [RelayCommand]
        private void AddMember()
        {
            var phone = MemberPhone.Trim();
            if (string.IsNullOrEmpty(phone) || !phone.StartsWith('+')) return;
            if (SelectedMembers.Any(m => m.Phone == phone)) return;
            SelectedMembers.Add(new MemberEntry { Phone = phone });
            MemberPhone = string.Empty;
        }

        [RelayCommand]
        private void RemoveMember(MemberEntry? member)
        {
            if (member != null) SelectedMembers.Remove(member);
        }

        [RelayCommand(CanExecute = nameof(CanCreate))]
        private async Task CreateAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                var result = await _apiClient.PostAsync<CreateGroupResponse>("/api/groups", new
                {
                    name = GroupName.Trim(),
                    memberPhones = SelectedMembers.Select(m => m.Phone).ToArray(),
                });

                if (!result.Success)
                {
                    ErrorMessage = result.Error ?? "Failed to create group";
                    return;
                }

                // Navigate back and open the new group
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }
    }

    public class MemberEntry
    {
        public string Phone { get; set; } = string.Empty;
        public string? UserId { get; set; }
    }

    public class CreateGroupResponse
    {
        public string GroupId { get; set; } = string.Empty;
    }
}
