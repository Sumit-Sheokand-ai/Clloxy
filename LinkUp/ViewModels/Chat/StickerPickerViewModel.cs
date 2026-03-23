using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    public partial class StickerPickerViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        public event Action<StickerItem>? StickerSelected;

        [ObservableProperty]
        public partial ObservableCollection<StickerPack> Packs { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<StickerItem> CurrentStickers { get; set; } = new();

        public StickerPickerViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            try
            {
                var response = await _apiClient.GetDataAsync<MyPacksResponse>("/api/stickers/my-packs");
                if (response?.Packs == null) return;

                Packs = new ObservableCollection<StickerPack>(
                    response.Packs.Select(p => new StickerPack
                    {
                        Id = p.Id,
                        Name = p.Name,
                        ThumbnailUrl = p.ThumbnailUrl,
                        Stickers = p.Stickers.Select(s => new StickerItem
                        {
                            Id = s.Id,
                            PackId = p.Id,
                            FileUrl = s.FileUrl,
                            Emoji = s.Emoji,
                        }).ToList(),
                    }));

                if (Packs.Count > 0)
                    SelectPack(Packs[0]);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Stickers] Load error: {ex.Message}");
            }
        }

        [RelayCommand]
        private void SelectPack(StickerPack pack)
        {
            foreach (var p in Packs) p.IsSelected = false;
            pack.IsSelected = true;
            CurrentStickers = new ObservableCollection<StickerItem>(pack.Stickers);
        }

        [RelayCommand]
        private async Task SelectStickerAsync(StickerItem sticker)
        {
            StickerSelected?.Invoke(sticker);
            await Shell.Current.GoToAsync("..");
        }

        private class MyPacksResponse
        {
            public List<PackDto> Packs { get; set; } = new();
        }
        private class PackDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string? ThumbnailUrl { get; set; }
            public List<StickerDto> Stickers { get; set; } = new();
        }
        private class StickerDto
        {
            public string Id { get; set; } = string.Empty;
            public string FileUrl { get; set; } = string.Empty;
            public string? Emoji { get; set; }
        }
    }

    public partial class StickerPack : ObservableObject
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ThumbnailUrl { get; set; }
        public List<StickerItem> Stickers { get; set; } = new();
        [ObservableProperty] public partial bool IsSelected { get; set; }
    }

    public class StickerItem
    {
        public string Id { get; set; } = string.Empty;
        public string PackId { get; set; } = string.Empty;
        public string FileUrl { get; set; } = string.Empty;
        public string? Emoji { get; set; }
    }
}
