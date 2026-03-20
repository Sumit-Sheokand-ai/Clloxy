namespace LinkUp.Controls
{
    public partial class VoiceNotePlayer : ContentView
    {
        private bool _isPlaying;

        public VoiceNotePlayer()
        {
            InitializeComponent();
        }

        private void OnPlayPauseClicked(object? sender, EventArgs e)
        {
            _isPlaying = !_isPlaying;
            PlayPauseButton.Source = _isPlaying ? "pause_icon.png" : "play_icon.png";
            // In production: use Plugin.Maui.Audio IAudioPlayer
        }

        private void OnSliderValueChanged(object? sender, ValueChangedEventArgs e)
        {
            // In production: seek audio player to e.NewValue * totalDuration
        }

        public void SetDuration(int seconds)
        {
            DurationLabel.Text = $"{seconds / 60}:{seconds % 60:D2}";
        }
    }
}
