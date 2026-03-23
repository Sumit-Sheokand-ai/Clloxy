namespace Clloxy.Controls
{
    public partial class WaveformView : ContentView
    {
        public static readonly BindableProperty SamplesProperty =
            BindableProperty.Create(nameof(Samples), typeof(IList<float>), typeof(WaveformView), null,
                propertyChanged: (b, o, n) => ((WaveformView)b).UpdateDrawable());

        public static readonly BindableProperty ProgressProperty =
            BindableProperty.Create(nameof(Progress), typeof(double), typeof(WaveformView), 0.0,
                propertyChanged: (b, o, n) => ((WaveformView)b).UpdateDrawable());

        public IList<float>? Samples
        {
            get => (IList<float>?)GetValue(SamplesProperty);
            set => SetValue(SamplesProperty, value);
        }

        public double Progress
        {
            get => (double)GetValue(ProgressProperty);
            set => SetValue(ProgressProperty, value);
        }

        public WaveformDrawable WaveformDrawable { get; } = new WaveformDrawable();

        public WaveformView()
        {
            InitializeComponent();
        }

        private void UpdateDrawable()
        {
            WaveformDrawable.Samples = Samples;
            WaveformDrawable.Progress = Progress;
            WaveformCanvas.Invalidate();
        }
    }

    public class WaveformDrawable : IDrawable
    {
        public IList<float>? Samples { get; set; }
        public double Progress { get; set; }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var samples = Samples;
            if (samples == null || samples.Count == 0)
            {
                // Draw placeholder bars
                samples = Enumerable.Range(0, 20).Select(i => 0.3f + 0.4f * (float)Math.Sin(i * 0.5)).ToList();
            }

            var barCount = samples.Count;
            var barWidth = dirtyRect.Width / (barCount * 1.5f);
            var spacing = barWidth * 0.5f;
            var centerY = dirtyRect.Height / 2;
            var progressX = dirtyRect.Width * (float)Progress;

            for (int i = 0; i < barCount; i++)
            {
                var x = i * (barWidth + spacing);
                var barHeight = Math.Max(3, samples[i] * dirtyRect.Height * 0.9f);

                canvas.FillColor = x <= progressX
                    ? Color.FromArgb("#7B4DE8")
                    : Color.FromArgb("#4A4A6A");

                var rect = new RectF(x, centerY - barHeight / 2, barWidth, barHeight);
                canvas.FillRoundedRectangle(rect, 2);
            }
        }
    }
}
