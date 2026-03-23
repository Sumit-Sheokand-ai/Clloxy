using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings;

public partial class PrivacyCheckupViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] string lastSeenVisibility = "Everyone";
    [ObservableProperty] string profilePhotoVisibility = "Everyone";
    [ObservableProperty] string aboutVisibility = "Everyone";
    [ObservableProperty] string groupsWhoCanAdd = "Everyone";
    [ObservableProperty] bool isLoading;

    public PrivacyCheckupViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<PrivacyResponse>("/api/users/me/privacy");
            if (result is null) return;
            LastSeenVisibility = Capitalize(result.LastSeenVisibility ?? "EVERYONE");
            ProfilePhotoVisibility = Capitalize(result.ProfilePhotoVisibility ?? "EVERYONE");
            AboutVisibility = Capitalize(result.AboutVisibility ?? "EVERYONE");
            GroupsWhoCanAdd = Capitalize(result.GroupsWhoCanAdd ?? "EVERYONE");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task ChangeLastSeen()
    {
        string? choice = await PickVisibility("Last Seen & Online", LastSeenVisibility);
        if (choice is null) return;
        await PatchPrivacy("lastSeenVisibility", choice.ToUpper());
        LastSeenVisibility = choice;
    }

    [RelayCommand]
    async Task ChangeProfilePhoto()
    {
        string? choice = await PickVisibility("Profile Photo", ProfilePhotoVisibility);
        if (choice is null) return;
        await PatchPrivacy("profilePhotoVisibility", choice.ToUpper());
        ProfilePhotoVisibility = choice;
    }

    [RelayCommand]
    async Task ChangeAbout()
    {
        string? choice = await PickVisibility("About", AboutVisibility);
        if (choice is null) return;
        await PatchPrivacy("aboutVisibility", choice.ToUpper());
        AboutVisibility = choice;
    }

    [RelayCommand]
    async Task ChangeGroups()
    {
        string? choice = await Shell.Current.DisplayActionSheet(
            "Who Can Add Me to Groups", "Cancel", null,
            "Everyone", "Contacts", "Nobody");
        if (choice is null || choice == "Cancel") return;
        await PatchPrivacy("groupsWhoCanAdd", choice.ToUpper());
        GroupsWhoCanAdd = choice;
    }

    [RelayCommand]
    async Task ApplyStrict()
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Apply Strict Settings",
            "This will set Last Seen, Profile Photo, and About to Contacts only, and set Groups to Nobody. Continue?",
            "Apply", "Cancel");
        if (!confirm) return;

        IsLoading = true;
        try
        {
            await _api.PostVoidAsync("/api/users/me/privacy/strict", new { });
            LastSeenVisibility = "Contacts";
            ProfilePhotoVisibility = "Contacts";
            AboutVisibility = "Contacts";
            GroupsWhoCanAdd = "Nobody";
            await Shell.Current.DisplayAlert("Done", "Strict privacy settings applied.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    private async Task PatchPrivacy(string field, string value)
    {
        IsLoading = true;
        try
        {
            await _api.PutVoidAsync("/api/users/me/privacy", new Dictionary<string, string> { [field] = value });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    private static async Task<string?> PickVisibility(string title, string current)
    {
        string? choice = await Shell.Current.DisplayActionSheet(
            title, "Cancel", null,
            "Everyone", "Contacts", "Nobody");
        if (choice is null || choice == "Cancel" || choice == current) return null;
        return choice;
    }

    private static string Capitalize(string s) => s switch
    {
        "EVERYONE" => "Everyone",
        "CONTACTS" => "Contacts",
        "NOBODY" or "NONE" => "Nobody",
        _ => s
    };

    private record PrivacyResponse(
        string? LastSeenVisibility,
        string? ProfilePhotoVisibility,
        string? AboutVisibility,
        string? GroupsWhoCanAdd,
        bool? ReadReceipts,
        bool? BlockUnknownMessages);
}
