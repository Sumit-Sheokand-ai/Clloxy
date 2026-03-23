using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings;

public partial class FolderItem : ObservableObject
{
    [ObservableProperty] string id = string.Empty;
    [ObservableProperty] string name = string.Empty;
    [ObservableProperty] int conversationCount;
}

public partial class ManageFoldersViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] bool isLoading;
    public ObservableCollection<FolderItem> Folders { get; } = new();

    public ManageFoldersViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<FolderListResponse>("/api/chat-folders");
            Folders.Clear();
            if (result?.Folders is null) return;
            foreach (var f in result.Folders)
                Folders.Add(new FolderItem
                {
                    Id = f.Id,
                    Name = f.Name,
                    ConversationCount = f.ConversationIds?.Count ?? 0
                });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task AddFolder()
    {
        string? name = await Shell.Current.DisplayPromptAsync("New Folder", "Folder name", placeholder: "e.g. Work");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var result = await _api.PostDataAsync<FolderCreateResponse>("/api/chat-folders", new { name, filterType = "CUSTOM" });
            Folders.Add(new FolderItem { Id = result?.Id ?? Guid.NewGuid().ToString(), Name = name });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    async Task Edit(FolderItem item)
    {
        string? name = await Shell.Current.DisplayPromptAsync("Rename Folder", "New name", initialValue: item.Name);
        if (string.IsNullOrWhiteSpace(name) || name == item.Name) return;
        try
        {
            await _api.PutVoidAsync($"/api/chat-folders/{item.Id}", new { name });
            item.Name = name;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    async Task Delete(string id)
    {
        bool confirm = await Shell.Current.DisplayAlert("Delete Folder", "Delete this folder? Chats will not be removed.", "Delete", "Cancel");
        if (!confirm) return;
        try
        {
            await _api.DeleteVoidAsync($"/api/chat-folders/{id}");
            var item = Folders.FirstOrDefault(f => f.Id == id);
            if (item != null) Folders.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private record FolderListResponse(List<FolderDto> Folders);
    private record FolderDto(string Id, string Name, string FilterType, List<string>? ConversationIds);
    private record FolderCreateResponse(string Id);
}
