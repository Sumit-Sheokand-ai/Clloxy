using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Status
{
    [QueryProperty(nameof(StatusId), "statusId")]
    public partial class StatusViewerViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private CancellationTokenSource? _timerCts;
        private const double StatusDurationSeconds = 5.0;

        [ObservableProperty]
        public partial string StatusId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial UserStatus? CurrentStatus { get; set; }

        [ObservableProperty]
        public partial double Progress { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public StatusViewerViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            if (string.IsNullOrEmpty(StatusId)) return;

            IsLoading = true;
            try
            {
                var dto = await _apiClient.GetDataAsync<StatusDto>($"/api/status/{StatusId}");
                if (dto != null)
                {
                    CurrentStatus = new UserStatus
                    {
                        Id = dto.Id,
                        UserId = dto.UserId,
                        UserName = dto.DisplayName,
                        AvatarUrl = dto.AvatarUrl,
                        MediaUrl = dto.MediaUrl,
                        Caption = dto.Caption,
                        ContentType = dto.ContentType,
                        CreatedAt = dto.CreatedAt,
                        ExpiresAt = dto.ExpiresAt,
                    };
                }

                // Mark as viewed (fire-and-forget)
                try { await _apiClient.PostVoidAsync($"/api/status/{StatusId}/view", new { }); } catch { }

                StartProgressTimer();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[StatusViewer] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void StartProgressTimer()
        {
            _timerCts?.Cancel();
            _timerCts = new CancellationTokenSource();
            var token = _timerCts.Token;
            Progress = 0;

            _ = Task.Run(async () =>
            {
                const int steps = 50;
                var stepDelay = TimeSpan.FromSeconds(StatusDurationSeconds / steps);
                for (int i = 1; i <= steps; i++)
                {
                    if (token.IsCancellationRequested) return;
                    await Task.Delay(stepDelay, token).ConfigureAwait(false);
                    var p = (double)i / steps;
                    MainThread.BeginInvokeOnMainThread(() => Progress = p);
                }

                // Auto-close after status duration
                if (!token.IsCancellationRequested)
                    MainThread.BeginInvokeOnMainThread(async () => await CloseAsync());
            }, token);
        }

        [RelayCommand]
        private async Task ReactAsync(string emoji)
        {
            if (string.IsNullOrEmpty(StatusId)) return;
            try
            {
                await _apiClient.PostVoidAsync($"/api/status/{StatusId}/react", new { emoji });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[StatusViewer] React error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task ReplyAsync()
        {
            if (CurrentStatus == null) return;
            _timerCts?.Cancel();
            await Shell.Current.GoToAsync($"Chat?peerId={CurrentStatus.UserId}");
        }

        [RelayCommand]
        private async Task CloseAsync()
        {
            _timerCts?.Cancel();
            await Shell.Current.GoToAsync("..");
        }

        private class StatusDto
        {
            public string Id { get; set; } = string.Empty;
            public string UserId { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string? AvatarUrl { get; set; }
            public string? MediaUrl { get; set; }
            public string? Caption { get; set; }
            public string ContentType { get; set; } = "image";
            public DateTime CreatedAt { get; set; }
            public DateTime ExpiresAt { get; set; }
        }
    }
}
