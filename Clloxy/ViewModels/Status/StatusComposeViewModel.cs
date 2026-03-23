using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Status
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

        [NotifyPropertyChangedFor(nameof(CanPost))]
        [ObservableProperty]
        public partial bool IsPosting { get; set; }

        [ObservableProperty]
        public partial ImageSource? SelectedMedia { get; set; }

        [ObservableProperty]
        public partial string SelectedAudience { get; set; } = "CONTACTS";

        public bool CanPost => !IsPosting && (HasMedia || !string.IsNullOrWhiteSpace(Caption));

        private static readonly HttpClient _uploadHttpClient = new();
        private string? _mediaFilePath;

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
                    _mediaFilePath = result.FullPath;
                    SelectedMedia = ImageSource.FromFile(result.FullPath);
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
            try
            {
                IsPosting = true;
                string? remoteMediaUrl = null;
                if (_mediaFilePath != null && File.Exists(_mediaFilePath))
                {
                    var presigned = await _apiClient.GetDataAsync<PresignedUrlDto>("/api/media/upload-url");
                    if (presigned?.Url != null)
                    {
                        var bytes = await File.ReadAllBytesAsync(_mediaFilePath);
                        using var content = new ByteArrayContent(bytes);
                        await _uploadHttpClient.PutAsync(presigned.Url, content);
                        remoteMediaUrl = presigned.PublicUrl ?? presigned.Url;
                    }
                }
                await _apiClient.PostVoidAsync("/api/status", new
                {
                    caption = Caption,
                    audience = SelectedAudience,
                    contentType = _mediaFilePath != null ? "image" : "text",
                    mediaUrl = remoteMediaUrl
                });
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
            finally
            {
                IsPosting = false;
            }
        }
    }

    public record PresignedUrlDto(string Url, string? PublicUrl);
}
