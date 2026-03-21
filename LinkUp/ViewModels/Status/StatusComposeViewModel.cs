using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Status
{
    public partial class StatusComposeViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPost))]
        public partial string Caption { get; set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPost))]
        public partial string? PreviewImageUrl { get; set; }

        [ObservableProperty]
        public partial bool HasMedia { get; set; }

        [ObservableProperty]
        public partial bool IsPosting { get; set; }

        public bool CanPost => !IsPosting && (HasMedia || !string.IsNullOrWhiteSpace(Caption));

        private string? _mediaUrl;

        public StatusComposeViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task PickMediaAsync()
        {
            try
            {
                var result = await MediaPicker.Default.PickPhotoAsync();
                if (result != null)
                {
                    PreviewImageUrl = result.FullPath;
                    _mediaUrl = result.FullPath;
                    HasMedia = true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[StatusCompose] Media pick error: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task PostStatusAsync()
        {
            if (!CanPost) return;
            IsPosting = true;
            try
            {
                await _apiClient.PostAsync<object>("/api/status", new
                {
                    mediaUrl = _mediaUrl,
                    caption = Caption,
                });
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[StatusCompose] Post error: {ex.Message}");
            }
            finally
            {
                IsPosting = false;
            }
        }
    }
}
