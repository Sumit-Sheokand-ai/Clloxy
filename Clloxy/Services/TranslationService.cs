using System.Threading.Tasks;

namespace Clloxy.Services
{
    public interface ITranslationService
    {
        Task<string?> TranslateAsync(string text, string targetLanguage);
        Task<bool> DownloadLanguageModelAsync(string languageCode);
    }

#if ANDROID
    public class TranslationService : ITranslationService
    {
        public Task<string?> TranslateAsync(string text, string targetLanguage)
        {
            // ML Kit on-device translation — requires Xamarin.GooglePlayServices.MLKit.Translate NuGet
            // when binding is stable. Degrades gracefully for now.
            return Task.FromResult<string?>(null);
        }

        public Task<bool> DownloadLanguageModelAsync(string languageCode)
            => Task.FromResult(false);
    }
#elif IOS
    public class TranslationService : ITranslationService
    {
        public Task<string?> TranslateAsync(string text, string targetLanguage)
            => Task.FromResult<string?>(null); // Apple Translation.framework — no Xamarin binding yet

        public Task<bool> DownloadLanguageModelAsync(string languageCode)
            => Task.FromResult(false);
    }
#else
    public class TranslationService : ITranslationService
    {
        public Task<string?> TranslateAsync(string text, string targetLanguage)
            => Task.FromResult<string?>(null);

        public Task<bool> DownloadLanguageModelAsync(string languageCode)
            => Task.FromResult(false);
    }
#endif
}
