using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Clloxy.ViewModels.Settings
{
    public partial class StorageDataViewModel : ObservableObject
    {
        [ObservableProperty]
        public partial string DatabaseSize { get; set; }

        [ObservableProperty]
        public partial string CacheSize { get; set; }

        [ObservableProperty]
        public partial bool AutoDownloadWifi { get; set; }

        [ObservableProperty]
        public partial bool AutoDownloadMobile { get; set; }

        public StorageDataViewModel()
        {
            DatabaseSize = "Calculating...";
            CacheSize = "Calculating...";
            AutoDownloadWifi   = Preferences.Default.Get(Constants.PrefAutoDownloadWifi, true);
            AutoDownloadMobile = Preferences.Default.Get(Constants.PrefAutoDownloadMobile, false);
        }

        [RelayCommand]
        private async Task LoadSizesAsync()
        {
            DatabaseSize = await Task.Run(MeasureDbSize);
            CacheSize    = await Task.Run(MeasureCacheSize);
        }

        [RelayCommand]
        private async Task ClearCacheAsync()
        {
            bool confirm = await Shell.Current.DisplayAlertAsync(
                "Clear Cache",
                "This will delete all locally cached media files. Downloaded media in chats will need to be re-downloaded.",
                "Clear", "Cancel");

            if (!confirm) return;

            await Task.Run(DeleteCacheFiles);
            CacheSize = await Task.Run(MeasureCacheSize);

            await Shell.Current.DisplayAlertAsync("Cache Cleared", "All cached media has been removed.", "OK");
        }

        partial void OnAutoDownloadWifiChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefAutoDownloadWifi, value);

        partial void OnAutoDownloadMobileChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefAutoDownloadMobile, value);

        private static string MeasureDbSize()
        {
            try
            {
                var dbPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "clloxy.db");
                if (!File.Exists(dbPath)) return "0 KB";
                var bytes = new FileInfo(dbPath).Length;
                return FormatSize(bytes);
            }
            catch { return "Unknown"; }
        }

        private static string MeasureCacheSize()
        {
            try
            {
                var cacheDir = FileSystem.CacheDirectory;
                if (!Directory.Exists(cacheDir)) return "0 KB";
                var bytes = Directory.EnumerateFiles(cacheDir, "*", SearchOption.AllDirectories)
                    .Sum(f => new FileInfo(f).Length);
                return FormatSize(bytes);
            }
            catch { return "Unknown"; }
        }

        private static void DeleteCacheFiles()
        {
            try
            {
                var cacheDir = FileSystem.CacheDirectory;
                if (!Directory.Exists(cacheDir)) return;
                foreach (var file in Directory.EnumerateFiles(cacheDir, "*", SearchOption.AllDirectories))
                {
                    try { File.Delete(file); } catch { /* skip locked files */ }
                }
            }
            catch { }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}
