using System.Threading.Tasks;

namespace Clloxy.Services
{
    public interface ITranscriptionService
    {
        Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US");
    }

#if ANDROID
    public class TranscriptionService : ITranscriptionService
    {
        public Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US")
        {
            // Android SpeechRecognizer works with microphone input in real-time.
            // File-based transcription requires ML Kit on-device STT (no stable Xamarin binding yet).
            return Task.FromResult<string?>(null);
        }
    }
#elif IOS
    public class TranscriptionService : ITranscriptionService
    {
        public Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US")
        {
            var recognizer = new Speech.SFSpeechRecognizer(
                Foundation.NSLocale.FromLocaleIdentifier(languageCode));
            if (recognizer == null || !recognizer.Available)
                return Task.FromResult<string?>(null);

            var request = new Speech.SFSpeechURLRecognitionRequest(
                Foundation.NSUrl.FromFilename(audioFilePath));
            request.ShouldReportPartialResults = false;

            var tcs = new TaskCompletionSource<string?>();
            recognizer.GetRecognitionTask(request, (result, error) =>
            {
                if (error != null)
                    tcs.TrySetResult(null);
                else if (result != null && result.Final)
                    tcs.TrySetResult(result.BestTranscription.FormattedString);
            });
            return tcs.Task;
        }
    }
#else
    public class TranscriptionService : ITranscriptionService
    {
        public Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US")
            => Task.FromResult<string?>(null);
    }
#endif
}
