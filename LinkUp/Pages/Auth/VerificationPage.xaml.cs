using LinkUp.ViewModels.Auth;

namespace LinkUp.Pages.Auth
{
    public partial class VerificationPage : ContentPage
    {
        private readonly VerificationViewModel _vm;
        private Entry[] _entries = null!;
        private Border[] _boxes = null!;

        // Colours kept as fields to avoid repeated parsing
        private static readonly Color _borderDefault = Color.FromArgb("#353158");
        private static readonly Color _borderActive  = Color.FromArgb("#7B4DE8");
        private static readonly Color _borderFilled  = Color.FromArgb("#7B4DE8");

        public VerificationPage(VerificationViewModel vm)
        {
            InitializeComponent();
            _vm = vm;
            BindingContext = vm;

            _entries = [OtpEntry1, OtpEntry2, OtpEntry3, OtpEntry4, OtpEntry5, OtpEntry6];
            _boxes   = [OtpBox1,   OtpBox2,   OtpBox3,   OtpBox4,   OtpBox5,   OtpBox6];

            foreach (var entry in _entries)
            {
                entry.TextChanged += OnOtpTextChanged;
                entry.Focused     += OnOtpFocused;
                entry.Unfocused   += OnOtpUnfocused;
            }

            // When the ViewModel clears Code (e.g. after failed verify), reset the boxes
            _vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(VerificationViewModel.Code)
                    && string.IsNullOrEmpty(_vm.Code))
                {
                    MainThread.BeginInvokeOnMainThread(ClearBoxes);
                }
            };
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _vm.OnPageAppearing();
            ClearBoxes();

            // Focus first box after a short delay so the keyboard appears
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150),
                () => _entries[0].Focus());
        }

        // ── OTP box event handlers ─────────────────────────────────────────────

        private void OnOtpFocused(object? sender, FocusEventArgs e)
        {
            var idx = Array.IndexOf(_entries, sender);
            if (idx >= 0)
                _boxes[idx].Stroke = new SolidColorBrush(_borderActive);
        }

        private void OnOtpUnfocused(object? sender, FocusEventArgs e)
        {
            var idx = Array.IndexOf(_entries, sender);
            if (idx >= 0)
                ApplyBoxStroke(idx);
        }

        private void OnOtpTextChanged(object? sender, TextChangedEventArgs e)
        {
            var entry = (Entry)sender!;
            var idx = Array.IndexOf(_entries, entry);
            if (idx < 0) return;

            // Handle paste: distribute digits starting at current box
            if (e.NewTextValue.Length > 1)
            {
                var digits = e.NewTextValue.Where(char.IsDigit).Take(6 - idx).ToArray();
                SilentSetText(entry, digits.Length > 0 ? digits[0].ToString() : string.Empty);

                for (int i = 1; i < digits.Length; i++)
                    SilentSetText(_entries[idx + i], digits[i].ToString());

                var nextIdx = Math.Min(idx + digits.Length, 5);
                _entries[nextIdx].Focus();
                SyncCode();
                return;
            }

            // Reject non-digit input
            if (e.NewTextValue.Length == 1 && !char.IsDigit(e.NewTextValue[0]))
            {
                SilentSetText(entry, e.OldTextValue ?? string.Empty);
                return;
            }

            // Single digit entered — move forward
            if (e.NewTextValue.Length == 1)
            {
                if (idx < 5) _entries[idx + 1].Focus();
            }
            // Character deleted — move backward
            else if (e.NewTextValue.Length == 0 && (e.OldTextValue?.Length ?? 0) > 0)
            {
                if (idx > 0) _entries[idx - 1].Focus();
            }

            ApplyBoxStroke(idx);
            SyncCode();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void SyncCode()
        {
            _vm.Code = string.Concat(_entries.Select(e => e.Text ?? string.Empty));
        }

        private void ApplyBoxStroke(int idx)
        {
            var filled = !string.IsNullOrEmpty(_entries[idx].Text);
            _boxes[idx].Stroke = new SolidColorBrush(filled ? _borderFilled : _borderDefault);
        }

        private void ClearBoxes()
        {
            foreach (var e in _entries) SilentSetText(e, string.Empty);
            foreach (var b in _boxes) b.Stroke = new SolidColorBrush(_borderDefault);
            _vm.Code = string.Empty;
        }

        /// <summary>Set text without triggering re-entrant TextChanged logic.</summary>
        private void SilentSetText(Entry entry, string value)
        {
            entry.TextChanged -= OnOtpTextChanged;
            entry.Text = value;
            entry.TextChanged += OnOtpTextChanged;
            var idx = Array.IndexOf(_entries, entry);
            if (idx >= 0) ApplyBoxStroke(idx);
        }
    }
}
