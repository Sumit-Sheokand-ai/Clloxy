using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Status
{
    public partial class StatusFeedViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthService _authService;

        [ObservableProperty]
        public partial ObservableCollection<UserStatus> ContactStatuses { get; set; } = new();

        [ObservableProperty]
        public partial string MyInitials { get; set; } = "?";

        [ObservableProperty]
        public partial string MyStatusSubtitle { get; set; } = "Tap to add status update";

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public StatusFeedViewModel(IApiClient apiClient, IAuthService authService)
        {
            _apiClient = apiClient;
            _authService = authService;
        }

        public async Task LoadAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetAsync<StatusFeedResponse>("/api/status/feed");
                if (response?.Data?.Statuses != null)
                {
                    ContactStatuses = new ObservableCollection<UserStatus>(
                        response.Data.Statuses.Select(s => new UserStatus
                        {
                            Id = s.Id,
                            UserId = s.UserId,
                            UserName = s.DisplayName,
                            MediaUrl = s.MediaUrl,
                            Caption = s.Caption,
                            CreatedAt = s.CreatedAt,
                            ExpiresAt = s.ExpiresAt,
                            ViewCount = s.ViewCount,
                            IsViewedByMe = s.ViewedByMe,
                        }));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Status] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task AddStatusAsync()
        {
            await Shell.Current.GoToAsync("StatusCompose");
        }

        [RelayCommand]
        private async Task ViewStatusAsync(UserStatus status)
        {
            await Shell.Current.GoToAsync($"StatusViewer?statusId={status.Id}");
        }

        private class StatusFeedResponse
        {
            public List<StatusDto> Statuses { get; set; } = new();
        }

        private class StatusDto
        {
            public string Id { get; set; } = string.Empty;
            public string UserId { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string? MediaUrl { get; set; }
            public string? Caption { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime ExpiresAt { get; set; }
            public int ViewCount { get; set; }
            public bool ViewedByMe { get; set; }
        }
    }
}
