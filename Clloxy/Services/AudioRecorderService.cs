using Plugin.Maui.Audio;

namespace Clloxy.Services
{
    /// <summary>
    /// Records voice notes using Plugin.Maui.Audio.
    /// Temp file is deleted immediately after the caller has encrypted and uploaded it.
    /// </summary>
    public class AudioRecorderService : IAsyncDisposable
    {
        private IAudioRecorder? _recorder;
        private string? _tempFilePath;
        private bool _isRecording;
        private DateTime _recordingStartedAt;

        public bool IsRecording => _isRecording;

        public async Task StartRecordingAsync()
        {
            if (_isRecording) return;

            var status = await Permissions.RequestAsync<Permissions.Microphone>();
            if (status != PermissionStatus.Granted)
                throw new UnauthorizedAccessException("Microphone permission denied");

            _tempFilePath = Path.Combine(FileSystem.CacheDirectory, $"voice_{Guid.NewGuid():N}.m4a");

            _recorder = AudioManager.Current.CreateRecorder();
            await _recorder.StartAsync(_tempFilePath);

            _recordingStartedAt = DateTime.UtcNow;
            _isRecording = true;
        }

        /// <summary>
        /// Stops recording and returns the raw audio bytes with duration.
        /// Deletes the temporary file immediately after reading.
        /// </summary>
        public async Task<(byte[] audioBytes, int durationSeconds)> StopRecordingAsync()
        {
            if (!_isRecording || _recorder == null || _tempFilePath == null)
                throw new InvalidOperationException("Not recording");

            _isRecording = false;

            await _recorder.StopAsync();
            _recorder = null;

            int durationSeconds = (int)Math.Max(1, (DateTime.UtcNow - _recordingStartedAt).TotalSeconds);

            byte[] audioBytes;
            if (File.Exists(_tempFilePath))
            {
                audioBytes = await File.ReadAllBytesAsync(_tempFilePath);
                File.Delete(_tempFilePath);
            }
            else
            {
                audioBytes = Array.Empty<byte>();
            }

            _tempFilePath = null;
            return (audioBytes, durationSeconds);
        }

        public async ValueTask DisposeAsync()
        {
            if (_isRecording && _recorder != null)
            {
                try { await _recorder.StopAsync(); } catch { }
            }

            if (_tempFilePath != null && File.Exists(_tempFilePath))
                File.Delete(_tempFilePath);
        }
    }
}
