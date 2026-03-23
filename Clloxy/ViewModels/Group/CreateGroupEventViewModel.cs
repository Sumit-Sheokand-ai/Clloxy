using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group;

[QueryProperty(nameof(GroupId), "groupId")]
public partial class CreateGroupEventViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] string groupId = string.Empty;
    [ObservableProperty] string title = string.Empty;
    [ObservableProperty] string description = string.Empty;
    [ObservableProperty] DateTime startDate = DateTime.Today;
    [ObservableProperty] TimeSpan startTime = TimeSpan.FromHours(DateTime.Now.Hour + 1);
    [ObservableProperty] bool hasEndTime;
    [ObservableProperty] DateTime endDate = DateTime.Today;
    [ObservableProperty] TimeSpan endTime = TimeSpan.FromHours(DateTime.Now.Hour + 2);
    [ObservableProperty] bool isLoading;

    public bool IsNotLoading => !IsLoading;
    public DateTime Today => DateTime.Today;

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(IsNotLoading));

    public CreateGroupEventViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Create()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            await Shell.Current.DisplayAlert("Error", "Please enter an event title.", "OK");
            return;
        }

        var startsAt = StartDate.Date + StartTime;
        if (startsAt < DateTime.Now)
        {
            await Shell.Current.DisplayAlert("Error", "Start time must be in the future.", "OK");
            return;
        }

        DateTime? endsAt = HasEndTime ? EndDate.Date + EndTime : null;
        if (endsAt.HasValue && endsAt.Value <= startsAt)
        {
            await Shell.Current.DisplayAlert("Error", "End time must be after start time.", "OK");
            return;
        }

        IsLoading = true;
        try
        {
            await _api.PostVoidAsync($"/api/groups/{GroupId}/events", new
            {
                title = Title,
                description = string.IsNullOrWhiteSpace(Description) ? null : Description,
                startsAt,
                endsAt
            });
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }
}
