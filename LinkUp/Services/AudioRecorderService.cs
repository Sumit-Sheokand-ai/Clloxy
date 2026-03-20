namespace LinkUp.Services
{
    /// <summary>
    /// Records voice notes to a temporary file.
    /// The temp file is deleted after encryption (never uploaded unencrypted).
    /// Uses Plugin.Maui.Audio for platform recording.
    /// </summary>
    public class AudioRecorderService : IDisposable
    {
        private string? _tempFilePath;
        private bool _isRecording;

        public bool IsRecording => _isRecording;

        public async Task StartRecordingAsync()
        {
            if (_isRecording) return;

            // Request microphone permission
            var status = await Permissions.RequestAsync<Permissions.Microphone>();
            if (status != PermissionStatus.Granted)
                throw new UnauthorizedAccessException("Microphone permission denied");

            // Create temp file in app's cache directory (NOT synced to cloud)
            _tempFilePath = Path.Combine(FileSystem.CacheDirectory, $"voice_{Guid.NewGuid():N}.ogg");
            _isRecording = true;

            // In production: use Plugin.Maui.Audio IAudioRecorder here
            // var recorder = AudioManager.Current.CreateRecorder();
            // await recorder.StartAsync(_tempFilePath);
        }

        public async Task<(byte[] audioBytes, int durationSeconds)> StopRecordingAsync()
        {
            if (!_isRecording || _tempFilePath == null)
                throw new InvalidOperationException("Not recording");

            _isRecording = false;

            // In production: stop Plugin.Maui.Audio recorder
            // await recorder.StopAsync();

            // Simulate for now
            var startTime = DateTime.UtcNow;
            await Task.Delay(1); // Yield

            byte[] audioBytes;
            if (File.Exists(_tempFilePath))
            {
                audioBytes = await File.ReadAllBytesAsync(_tempFilePath);
                // Delete unencrypted temp file immediately
                File.Delete(_tempFilePath);
            }
            else
            {
                audioBytes = Array.Empty<byte>();
            }

            _tempFilePath = null;
            var durationSeconds = 5; // Replace with actual duration from recorder

            return (audioBytes, durationSeconds);
        }

        public void Dispose()
        {
            if (_tempFilePath != null && File.Exists(_tempFilePath))
                File.Delete(_tempFilePath);
        }
    }
}
