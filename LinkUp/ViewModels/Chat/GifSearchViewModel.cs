using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace LinkUp.ViewModels.Chat
{
    public class GifItem
    {
        public string Id { get; set; } = string.Empty;
        public string PreviewUrl { get; set; } = string.Empty;
        public string FullUrl { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    public partial class GifSearchViewModel : ObservableObject
    {
        private const string TenorApiKey = "AIzaSyAyimkuYQYF_FXVALexPjHeggkIwi1gU8o"; // public demo key
        private const string TenorApiBase = "https://tenor.googleapis.com/v2";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        [ObservableProperty]
        public partial string SearchQuery { get; set; } = string.Empty;

        [ObservableProperty]
        public partial ObservableCollection<GifItem> Gifs { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public bool IsNotLoading => !IsLoading;

        // Result passed back to ChatViewModel
        public Action<GifItem>? OnGifSelected { get; set; }

        public GifSearchViewModel()
        {
            // Load trending GIFs on start
            _ = LoadTrendingAsync();
        }

        private async Task LoadTrendingAsync()
        {
            IsLoading = true;
            OnPropertyChanged(nameof(IsNotLoading));
            try
            {
                var url = $"{TenorApiBase}/featured?key={TenorApiKey}&limit=24&media_filter=gif";
                var response = await Http.GetFromJsonAsync<TenorResponse>(url);
                PopulateGifs(response);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GIF] Trending failed: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
                OnPropertyChanged(nameof(IsNotLoading));
            }
        }

        [RelayCommand]
        private async Task SearchAsync()
        {
            var q = SearchQuery.Trim();
            if (string.IsNullOrEmpty(q))
            {
                await LoadTrendingAsync();
                return;
            }

            IsLoading = true;
            OnPropertyChanged(nameof(IsNotLoading));
            try
            {
                var url = $"{TenorApiBase}/search?key={TenorApiKey}&q={Uri.EscapeDataString(q)}&limit=24&media_filter=gif";
                var response = await Http.GetFromJsonAsync<TenorResponse>(url);
                PopulateGifs(response);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[GIF] Search failed: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
                OnPropertyChanged(nameof(IsNotLoading));
            }
        }

        [RelayCommand]
        private async Task SelectGifAsync(GifItem gif)
        {
            OnGifSelected?.Invoke(gif);
            await Shell.Current.GoToAsync("..");
        }

        private void PopulateGifs(TenorResponse? response)
        {
            Gifs.Clear();
            if (response?.Results == null) return;
            foreach (var r in response.Results)
            {
                var gif = r.MediaFormats?.Gif ?? r.MediaFormats?.TinyGif;
                var preview = r.MediaFormats?.NanoGif ?? r.MediaFormats?.TinyGif;
                if (gif == null) continue;
                Gifs.Add(new GifItem
                {
                    Id = r.Id,
                    FullUrl = gif.Url,
                    PreviewUrl = preview?.Url ?? gif.Url,
                    Title = r.Title ?? string.Empty,
                });
            }
        }

        // Tenor v2 API response models
        private class TenorResponse
        {
            [JsonPropertyName("results")]
            public List<TenorResult>? Results { get; set; }
        }

        private class TenorResult
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = string.Empty;

            [JsonPropertyName("title")]
            public string? Title { get; set; }

            [JsonPropertyName("media_formats")]
            public TenorFormats? MediaFormats { get; set; }
        }

        private class TenorFormats
        {
            [JsonPropertyName("gif")]
            public TenorMedia? Gif { get; set; }

            [JsonPropertyName("tinygif")]
            public TenorMedia? TinyGif { get; set; }

            [JsonPropertyName("nanogif")]
            public TenorMedia? NanoGif { get; set; }
        }

        private class TenorMedia
        {
            [JsonPropertyName("url")]
            public string Url { get; set; } = string.Empty;
        }
    }
}
