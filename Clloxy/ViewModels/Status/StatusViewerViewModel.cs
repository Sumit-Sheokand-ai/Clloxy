using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Status
{
    [QueryProperty(nameof(UserId), "userId")]
    public partial class StatusViewerViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty] public partial string? UserId { get; set; }
        [ObservableProperty] public partial List<UserStatus> Stories { get; set; } = [];
        [ObservableProperty] public partial int CurrentIndex { get; set; }
        [ObservableProperty] public partial double Progress { get; set; }
        [ObservableProperty] public partial bool IsLoading { get; set; }

        public UserStatus? CurrentStatus => Stories.Count > 0 && CurrentIndex < Stories.Count
            ? Stories[CurrentIndex] : null;

        public StatusViewerViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        partial void OnUserIdChanged(string? value)
        {
            if (!string.IsNullOrEmpty(value))
                _ = LoadStoriesAsync(value);
        }

        partial void OnCurrentIndexChanged(int value)
        {
            OnPropertyChanged(nameof(CurrentStatus));
            Progress = 0;
            _ = MarkViewedAsync();
        }

        public async Task LoadStoriesAsync(string userId)
        {
            IsLoading = true;
            try
            {
                Stories = await _apiClient.GetDataAsync<List<UserStatus>>($"/api/status/{userId}/stories") ?? [];
                CurrentIndex = 0;
                Progress = 0;
                if (Stories.Count > 0) await MarkViewedAsync();
            }
            catch { Stories = []; }
            finally { IsLoading = false; }
        }

        private async Task MarkViewedAsync()
        {
            if (CurrentIndex < Stories.Count)
            {
                try { await _apiClient.PostAsync<object>($"/api/status/{Stories[CurrentIndex].Id}/view", new { }); }
                catch { /* best-effort */ }
            }
        }

        [RelayCommand]
        private async Task Next()
        {
            if (CurrentIndex < Stories.Count - 1)
                CurrentIndex++;
            else
                await Shell.Current.GoToAsync("..");
        }

        [RelayCommand]
        private async Task Previous()
        {
            if (CurrentIndex > 0) CurrentIndex--;
        }

        [RelayCommand]
        private async Task Close() => await Shell.Current.GoToAsync("..");
    }
}
