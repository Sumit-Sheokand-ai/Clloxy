namespace LinkUp.Controls
{
    public partial class VoiceNoteRecorder : ContentView
    {
        public event EventHandler? Cancelled;
        public event EventHandler? SendRequested;

        private System.Timers.Timer? _timer;
        private int _seconds;

        public VoiceNoteRecorder()
        {
            InitializeComponent();
        }

        public void StartTimer()
        {
            _seconds = 0;
            _timer = new System.Timers.Timer(1000);
            _timer.Elapsed += (_, _) =>
            {
                _seconds++;
                MainThread.BeginInvokeOnMainThread(() =>
                    TimerLabel.Text = $"{_seconds / 60}:{_seconds % 60:D2}");
            };
            _timer.Start();
        }

        public void StopTimer()
        {
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;
        }

        private void OnCancelClicked(object? sender, EventArgs e)
        {
            StopTimer();
            Cancelled?.Invoke(this, EventArgs.Empty);
        }

        private void OnSendClicked(object? sender, EventArgs e)
        {
            StopTimer();
            SendRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
