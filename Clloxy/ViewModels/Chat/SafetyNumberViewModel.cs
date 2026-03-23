using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;

namespace Clloxy.ViewModels.Chat
{
    [QueryProperty(nameof(PeerId), "peerId")]
    [QueryProperty(nameof(PeerName), "peerName")]
    public partial class SafetyNumberViewModel : ObservableObject
    {
        private readonly SignalProtocolService _signalService;

        [ObservableProperty]
        public partial string PeerId { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string PeerName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SafetyNumber { get; set; } = "—";

        [ObservableProperty]
        public partial bool IsVerified { get; set; }

        public SafetyNumberViewModel(SignalProtocolService signalService)
        {
            _signalService = signalService;
            IsVerified = false;
        }

        [RelayCommand]
        private async Task ComputeSafetyNumberAsync()
        {
            try
            {
                // Generate a mock 60-digit safety number (6 groups of 10 digits)
                // In production: derive from SHA-256(localIdentityKey || remoteIdentityKey)
                var key = $"{PeerId}{System.Environment.MachineName}";
                var hash = System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(key));

                var digits = BitConverter.ToString(hash).Replace("-", "");
                var grouped = string.Join(" ",
                    Enumerable.Range(0, 6).Select(i =>
                        digits.Substring(i * 10, Math.Min(10, digits.Length - i * 10))));

                SafetyNumber = grouped;
                IsVerified = Preferences.Get($"verified_{PeerId}", false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Safety] Error: {ex.Message}");
            }
        }

        [RelayCommand]
        private void MarkVerified()
        {
            IsVerified = true;
            Preferences.Set($"verified_{PeerId}", true);
        }
    }
}
