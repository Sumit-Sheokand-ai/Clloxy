using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings;

public partial class StatusAudienceViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] bool isEveryone = true;
    [ObservableProperty] bool isContactsExcept;
    [ObservableProperty] bool isCustom;
    [ObservableProperty] int excludedCount;
    [ObservableProperty] int includedCount;
    [ObservableProperty] bool isLoading;

    public bool IsNotLoading => !IsLoading;

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(IsNotLoading));

    public StatusAudienceViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<AudienceResponse>("/api/status-audience");
            if (result is null) return;

            IsEveryone = result.AudienceType == "CONTACTS";
            IsContactsExcept = result.AudienceType == "CONTACTS_EXCEPT";
            IsCustom = result.AudienceType == "CUSTOM";
            ExcludedCount = result.ExcludedUserIds?.Count ?? 0;
            IncludedCount = result.IncludedUserIds?.Count ?? 0;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task Save()
    {
        string audienceType = IsContactsExcept ? "CONTACTS_EXCEPT" : IsCustom ? "CUSTOM" : "CONTACTS";
        IsLoading = true;
        try
        {
            await _api.PutVoidAsync("/api/status-audience", new { audienceType });
            await Shell.Current.DisplayAlert("Saved", "Status audience updated.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    private record AudienceResponse(string AudienceType, List<string>? ExcludedUserIds, List<string>? IncludedUserIds);
}
