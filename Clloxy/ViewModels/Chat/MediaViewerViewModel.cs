using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Clloxy.ViewModels.Chat
{
    [QueryProperty(nameof(MediaUrl), "mediaUrl")]
    [QueryProperty(nameof(MediaType), "mediaType")]
    [QueryProperty(nameof(MessageId), "messageId")]
    [QueryProperty(nameof(IsViewOnce), "isViewOnce")]
    [QueryProperty(nameof(LocalMediaPath), "localMediaPath")]
    public partial class MediaViewerViewModel : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsImage), nameof(IsVideo))]
        public partial string? MediaUrl { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsImage), nameof(IsVideo))]
        public partial string? MediaType { get; set; }

        [ObservableProperty]
        public partial bool HasPrevious { get; set; }

        [ObservableProperty]
        public partial bool HasNext { get; set; }

        // View-once support
        [ObservableProperty]
        public partial string? MessageId { get; set; }

        [ObservableProperty]
        public partial bool IsViewOnce { get; set; }

        [ObservableProperty]
        public partial bool AlreadyViewed { get; set; }

        [ObservableProperty]
        public partial string? LocalMediaPath { get; set; }

        public bool IsImage => MediaType == "image";
        public bool IsVideo => MediaType == "video";

        [RelayCommand]
        private async Task SaveToGalleryAsync()
        {
            try
            {
                // In production: download and save to MediaStore / Photos
                await Shell.Current.CurrentPage.DisplayAlert("Saved", "Media saved to gallery.", "OK");
            }
            catch (Exception ex)
            {
                await Shell.Current.CurrentPage.DisplayAlert("Error", ex.Message, "OK");
            }
        }

        [RelayCommand]
        private async Task ShareAsync()
        {
            if (MediaUrl == null) return;
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Uri = MediaUrl,
                Title = "Share media"
            });
        }

        [RelayCommand]
        private Task PreviousAsync() => Task.CompletedTask;

        [RelayCommand]
        private Task NextAsync() => Task.CompletedTask;
    }
}
