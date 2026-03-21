using CommunityToolkit.Mvvm.ComponentModel;
using Plugin.Maui.Audio;

namespace LinkUp.Services
{
    /// <summary>
    /// Downloads, decrypts, and plays voice notes using Plugin.Maui.Audio.
    /// Never writes decrypted audio to disk — pipes through a MemoryStream.
    /// </summary>
    public partial class AudioPlayerService : ObservableObject, IAsyncDisposable
    {
        private readonly MediaEncryptionService _mediaEncryption;

        [ObservableProperty]
        public partial string? CurrentMessageId { get; set; }

        [ObservableProperty]
        public partial bool IsPlaying { get; set; }

        [ObservableProperty]
        public partial double Position { get; set; } // 0.0 to 1.0

        [ObservableProperty]
        public partial int ElapsedSeconds { get; set; }

        [ObservableProperty]
        public partial double Speed { get; set; } = 1.0;

        public event Action<string, double>? PositionChanged;

        private IAudioPlayer? _player;
        private IDispatcherTimer? _timer;
        private int _totalSeconds;

        public AudioPlayerService(MediaEncryptionService mediaEncryption)
        {
            _mediaEncryption = mediaEncryption;
        }

        /// <summary>
        /// Downloads, decrypts, and plays audio.
        /// Toggles pause/resume if the same messageId is active.
        /// </summary>
        public async Task PlayAsync(string mediaUrl, string messageId, int totalSeconds, byte[]? mediaKey = null)
        {
            // Toggle pause/resume for the same track
            if (CurrentMessageId == messageId)
            {
                if (IsPlaying) { await PauseAsync(); return; }
                // Resume existing player
                _player?.Play();
                IsPlaying = true;
                StartTimer();
                return;
            }

            // Stop any existing playback
            await StopAsync();

            CurrentMessageId = messageId;
            _totalSeconds = totalSeconds > 0 ? totalSeconds : 1;
            ElapsedSeconds = 0;
            Position = 0;

            try
            {
                // Download
                using var http = new HttpClient();
                var audioBytes = await http.GetByteArrayAsync(mediaUrl);

                // Decrypt if a media key was provided (E2EE voice notes)
                Stream audioStream;
                if (mediaKey != null && mediaKey.Length > 0)
                {
                    var decrypted = await _mediaEncryption.DecryptAsync(audioBytes, mediaKey);
                    audioStream = new MemoryStream(decrypted);
                }
                else
                {
                    audioStream = new MemoryStream(audioBytes);
                }

                _player = AudioManager.Current.CreatePlayer(audioStream);
                _player.PlaybackEnded += OnPlaybackEnded;

                if (Speed != 1.0)
                    _player.Speed = Speed;

                _player.Play();
                IsPlaying = true;

                // Prefer player's actual duration if available
                if (_player.Duration > 0)
                    _totalSeconds = (int)Math.Max(1, _player.Duration);

                StartTimer();
            }
            catch (Exception ex)
            {
                IsPlaying = false;
                CurrentMessageId = null;
                System.Diagnostics.Debug.WriteLine($"[AudioPlayer] Play failed: {ex.Message}");
                throw;
            }
        }

        public Task PauseAsync()
        {
            _player?.Pause();
            IsPlaying = false;
            StopTimer();
            return Task.CompletedTask;
        }

        public Task SeekAsync(double position)
        {
            position = Math.Clamp(position, 0, 1);
            Position = position;
            ElapsedSeconds = (int)(position * _totalSeconds);

            if (_player != null)
                _player.Seek(position * _totalSeconds);

            PositionChanged?.Invoke(CurrentMessageId ?? string.Empty, position);
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            StopTimer();
            if (_player != null)
            {
                _player.PlaybackEnded -= OnPlaybackEnded;
                _player.Stop();
                _player.Dispose();
                _player = null;
            }
            IsPlaying = false;
            CurrentMessageId = null;
            Position = 0;
            ElapsedSeconds = 0;
            return Task.CompletedTask;
        }

        public void SetSpeed(double speed)
        {
            Speed = speed;
            if (_player != null)
                _player.Speed = speed;
        }

        private void OnPlaybackEnded(object? sender, EventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                IsPlaying = false;
                StopTimer();
                Position = 0;
                ElapsedSeconds = 0;
            });
        }

        private void StartTimer()
        {
            StopTimer();
            _timer = Application.Current?.Dispatcher.CreateTimer();
            if (_timer == null) return;
            _timer.Interval = TimeSpan.FromMilliseconds(100);
            _timer.Tick += OnTimerTick;
            _timer.Start();
        }

        private void StopTimer()
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Tick -= OnTimerTick;
                _timer = null;
            }
        }

        private void OnTimerTick(object? sender, EventArgs e)
        {
            if (!IsPlaying || _player == null) return;

            // Use player's real CurrentPosition if available, otherwise estimate
            double elapsed = _player.CurrentPosition > 0 ? _player.CurrentPosition : (Position * _totalSeconds + 0.1 * Speed);
            Position = Math.Min(1.0, elapsed / _totalSeconds);
            ElapsedSeconds = (int)elapsed;

            PositionChanged?.Invoke(CurrentMessageId ?? string.Empty, Position);
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
        }
    }
}
