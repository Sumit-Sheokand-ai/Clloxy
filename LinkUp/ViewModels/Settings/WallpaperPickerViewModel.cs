using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LinkUp.ViewModels.Settings
{
    public partial class WallpaperPickerViewModel : ObservableObject
    {
        public static readonly IReadOnlyList<WallpaperOption> Presets =
        [
            new("Default",   "#1A1A2E", null),
            new("Midnight",  "#0D0D0D", null),
            new("Ocean",     "#0A3D62", null),
            new("Forest",    "#1B4332", null),
            new("Dusk",      "#4A0E8F", null),
            new("Sunset",    "#7B2D00", null),
            new("Arctic",    "#1C3A4A", null),
            new("Rose",      "#3D0C1A", null),
        ];

        [ObservableProperty]
        public partial string SelectedPreset { get; set; }

        public WallpaperPickerViewModel()
        {
            SelectedPreset = Preferences.Default.Get(Constants.PrefChatWallpaper, "Default");
        }

        [RelayCommand]
        private async Task SelectPresetAsync(WallpaperOption option)
        {
            Preferences.Default.Set(Constants.PrefChatWallpaper, option.Name);
            SelectedPreset = option.Name;
            await Shell.Current.DisplayAlertAsync("Wallpaper Set",
                $"Chat wallpaper changed to \"{option.Name}\".", "OK");
        }

        [RelayCommand]
        private async Task PickCustomImageAsync()
        {
            var file = await FilePicker.PickAsync(new PickOptions
            {
                PickerTitle = "Choose Wallpaper Image",
                FileTypes = FilePickerFileType.Images,
            });

            if (file is null) return;

            Preferences.Default.Set(Constants.PrefChatWallpaper, file.FullPath);
            SelectedPreset = "Custom";
        }
    }

    public record WallpaperOption(string Name, string Color, string? ImagePath);
}
