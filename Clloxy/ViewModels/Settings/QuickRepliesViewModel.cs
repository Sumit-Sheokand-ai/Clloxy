using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings;

public partial class QuickReplyItem : ObservableObject
{
    [ObservableProperty] string id = string.Empty;
    [ObservableProperty] string shortcut = string.Empty;
    [ObservableProperty] string message = string.Empty;
}

public partial class QuickRepliesViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] bool isLoading;
    public ObservableCollection<QuickReplyItem> QuickReplies { get; } = new();

    public QuickRepliesViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<QuickRepliesResponse>("/api/quick-replies");
            QuickReplies.Clear();
            if (result?.QuickReplies is null) return;
            foreach (var r in result.QuickReplies)
                QuickReplies.Add(new QuickReplyItem { Id = r.Id, Shortcut = r.Shortcut, Message = r.Message });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task ShowAddDialog()
    {
        string shortcut = await Shell.Current.DisplayPromptAsync("New Quick Reply", "Shortcut (e.g. /thanks)", placeholder: "/shortcut");
        if (string.IsNullOrWhiteSpace(shortcut)) return;
        if (!shortcut.StartsWith('/')) shortcut = '/' + shortcut;

        string message = await Shell.Current.DisplayPromptAsync("New Quick Reply", "Message text");
        if (string.IsNullOrWhiteSpace(message)) return;

        try
        {
            var result = await _api.PostDataAsync<QuickReplyCreateResponse>("/api/quick-replies", new { shortcut, message });
            QuickReplies.Add(new QuickReplyItem { Id = result?.Id ?? Guid.NewGuid().ToString(), Shortcut = shortcut, Message = message });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    async Task Edit(QuickReplyItem item)
    {
        string message = await Shell.Current.DisplayPromptAsync("Edit Quick Reply", $"Message for {item.Shortcut}", initialValue: item.Message);
        if (string.IsNullOrWhiteSpace(message) || message == item.Message) return;

        try
        {
            await _api.PutVoidAsync($"/api/quick-replies/{item.Id}", new { message });
            item.Message = message;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    async Task Delete(string id)
    {
        bool confirm = await Shell.Current.DisplayAlert("Delete Quick Reply", "Are you sure?", "Delete", "Cancel");
        if (!confirm) return;
        try
        {
            await _api.DeleteVoidAsync($"/api/quick-replies/{id}");
            var item = QuickReplies.FirstOrDefault(r => r.Id == id);
            if (item != null) QuickReplies.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private record QuickRepliesResponse(List<QuickReplyDto> QuickReplies);
    private record QuickReplyDto(string Id, string Shortcut, string Message, DateTime CreatedAt);
    private record QuickReplyCreateResponse(string Id);
}
