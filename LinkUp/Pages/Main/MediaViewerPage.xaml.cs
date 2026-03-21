namespace LinkUp.Pages.Main
{
    public partial class MediaViewerPage : ContentPage
    {
        private double _currentScale = 1;
        private double _startScale = 1;

        public MediaViewerPage(ViewModels.Chat.MediaViewerViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        private void OnPinchUpdated(object? sender, PinchGestureUpdatedEventArgs e)
        {
            if (e.Status == GestureStatus.Started)
                _startScale = _currentScale;

            if (e.Status == GestureStatus.Running)
            {
                _currentScale = Math.Clamp(_startScale * e.Scale, 1, 4);
                if (sender is Image img)
                {
                    img.Scale = _currentScale;
                }
            }

            if (e.Status == GestureStatus.Completed)
            {
                if (_currentScale < 1.1)
                {
                    _currentScale = 1;
                    if (sender is Image img) img.Scale = 1;
                }
            }
        }

        private void OnDoubleTap(object? sender, TappedEventArgs e)
        {
            if (_currentScale > 1)
            {
                _currentScale = 1;
                if (sender is Image img)
                    img.ScaleTo(1, 200);
            }
            else
            {
                _currentScale = 2;
                if (sender is Image img)
                    img.ScaleTo(2, 200);
            }
        }
    }
}
