using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group;

public partial class GroupEventItem : ObservableObject
{
    [ObservableProperty] string id = string.Empty;
    [ObservableProperty] string title = string.Empty;
    [ObservableProperty] string? description;
    [ObservableProperty] DateTime startsAt;
    [ObservableProperty] DateTime? endsAt;
    [ObservableProperty] int goingCount;
    [ObservableProperty] string rsvpLabel = "RSVP";

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
}

public partial class GroupEventsViewModel : ObservableObject
{
    private readonly IApiClient _api;
    private string _groupId = string.Empty;

    [ObservableProperty] bool isLoading;
    public ObservableCollection<GroupEventItem> Events { get; } = new();

    public GroupEventsViewModel(IApiClient api)
    {
        _api = api;
    }

    public void Init(string groupId) => _groupId = groupId;

    [RelayCommand]
    async Task Load()
    {
        if (string.IsNullOrEmpty(_groupId)) return;
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<EventListResponse>($"/api/groups/{_groupId}/events");
            Events.Clear();
            if (result?.Events is null) return;
            foreach (var e in result.Events)
                Events.Add(new GroupEventItem
                {
                    Id = e.Id,
                    Title = e.Title,
                    Description = e.Description,
                    StartsAt = e.StartsAt,
                    EndsAt = e.EndsAt,
                    GoingCount = e.GoingCount,
                    RsvpLabel = e.UserRsvp == "GOING" ? "Going ✓" : "RSVP"
                });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task CreateEvent()
    {
        await Shell.Current.GoToAsync($"createGroupEvent?groupId={_groupId}");
    }

    [RelayCommand]
    async Task Rsvp(GroupEventItem item)
    {
        string? choice = await Shell.Current.DisplayActionSheet(
            $"RSVP for {item.Title}", "Cancel", null,
            "Going", "Not Going", "Maybe");
        if (choice is null || choice == "Cancel") return;

        string status = choice switch
        {
            "Going" => "GOING",
            "Not Going" => "NOT_GOING",
            _ => "MAYBE"
        };

        try
        {
            await _api.PostVoidAsync($"/api/groups/{_groupId}/events/{item.Id}/rsvp", new { status });
            item.RsvpLabel = choice == "Going" ? "Going ✓" : choice;
            if (choice == "Going") item.GoingCount++;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private record EventListResponse(List<EventDto> Events);
    private record EventDto(string Id, string Title, string? Description, DateTime StartsAt, DateTime? EndsAt, int GoingCount, string? UserRsvp);
}
