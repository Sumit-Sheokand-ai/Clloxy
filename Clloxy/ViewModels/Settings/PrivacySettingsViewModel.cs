using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class PrivacySettingsViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        public List<string> VisibilityOptions { get; } = new() { "EVERYONE", "CONTACTS", "NOBODY" };
        public List<string> GroupAddOptions { get; } = new() { "EVERYONE", "CONTACTS", "ADMINS" };

        [ObservableProperty] public partial string LastSeenVisibility { get; set; } = "EVERYONE";
        [ObservableProperty] public partial string ProfilePhotoVisibility { get; set; } = "EVERYONE";
        [ObservableProperty] public partial string AboutVisibility { get; set; } = "EVERYONE";
        [ObservableProperty] public partial string StatusVisibility { get; set; } = "CONTACTS";
        [ObservableProperty] public partial bool ReadReceiptsEnabled { get; set; } = true;
        [ObservableProperty] public partial bool SilenceUnknownCallers { get; set; }
        [ObservableProperty] public partial string GroupsWhoCanAdd { get; set; } = "EVERYONE";
        [ObservableProperty] public partial bool IsBusy { get; set; }
        [ObservableProperty] public partial bool IsLoading { get; set; }
        [ObservableProperty] public partial string? ErrorMessage { get; set; }

        // Boolean convenience aliases used by simple toggle UIs
        public bool LastSeenVisible
        {
            get => LastSeenVisibility == "EVERYONE";
            set => LastSeenVisibility = value ? "EVERYONE" : "CONTACTS";
        }

        public bool ProfilePhotoVisible
        {
            get => ProfilePhotoVisibility == "EVERYONE";
            set => ProfilePhotoVisibility = value ? "EVERYONE" : "CONTACTS";
        }

        public PrivacySettingsViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<PrivacyResponse>("/api/users/me/privacy");
                if (response == null) return;
                LastSeenVisibility = response.LastSeenVisibility ?? "EVERYONE";
                ProfilePhotoVisibility = response.ProfilePhotoVisibility ?? "EVERYONE";
                AboutVisibility = response.AboutVisibility ?? "EVERYONE";
                StatusVisibility = response.StatusVisibility ?? "CONTACTS";
                ReadReceiptsEnabled = response.ReadReceiptsEnabled ?? true;
                SilenceUnknownCallers = response.SilenceUnknownCallers ?? false;
                GroupsWhoCanAdd = response.GroupsWhoCanAdd ?? "EVERYONE";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Privacy] Load error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            IsBusy = true;
            try
            {
                await _apiClient.PutVoidAsync("/api/users/me/privacy", new
                {
                    lastSeenVisibility = LastSeenVisibility,
                    profilePhotoVisibility = ProfilePhotoVisibility,
                    aboutVisibility = AboutVisibility,
                    statusVisibility = StatusVisibility,
                    readReceiptsEnabled = ReadReceiptsEnabled,
                    silenceUnknownCallers = SilenceUnknownCallers,
                    groupsWhoCanAdd = GroupsWhoCanAdd,
                });
                await Shell.Current.DisplayAlert("Saved", "Privacy settings saved.", "OK");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
            finally { IsBusy = false; }
        }

        private class PrivacyResponse
        {
            public string? LastSeenVisibility { get; set; }
            public string? ProfilePhotoVisibility { get; set; }
            public string? AboutVisibility { get; set; }
            public string? StatusVisibility { get; set; }
            public bool? ReadReceiptsEnabled { get; set; }
            public bool? SilenceUnknownCallers { get; set; }
            public string? GroupsWhoCanAdd { get; set; }
        }
    }
}
