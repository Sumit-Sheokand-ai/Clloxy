using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;
using LinkUp.Services;

namespace LinkUp.ViewModels.Call
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    [QueryProperty(nameof(CallId), "CallId")]
    [QueryProperty(nameof(IsVideo), "IsVideo")]
    public partial class GroupCallViewModel : ObservableObject, IDisposable
    {
        private readonly IApiClient _apiClient;
        private readonly WebSocketService _wsService;

        [ObservableProperty] public partial string GroupId { get; set; } = string.Empty;
        [ObservableProperty] public partial string CallId { get; set; } = string.Empty;
        [ObservableProperty] public partial bool IsVideo { get; set; }
        [ObservableProperty] public partial bool IsMuted { get; set; }
        [ObservableProperty] public partial bool IsCameraOff { get; set; }
        [ObservableProperty] public partial string GroupName { get; set; } = string.Empty;
        [ObservableProperty] public partial string CallDuration { get; set; } = "00:00";
        [ObservableProperty] public partial ObservableCollection<CallParticipant> Participants { get; set; } = new();
        /// <summary>LiveKit WebView URL — set after joining the call room.</summary>
        [ObservableProperty] public partial string? LiveKitWebViewUrl { get; set; }

        public string MuteIcon => IsMuted ? "🔇" : "🎤";
        public string CameraIcon => IsCameraOff ? "📵" : "📷";

        partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(MuteIcon));
        partial void OnIsCameraOffChanged(bool value) => OnPropertyChanged(nameof(CameraIcon));

        private System.Timers.Timer? _durationTimer;
        private DateTime _callStarted;

        public GroupCallViewModel(IApiClient apiClient, WebSocketService wsService)
        {
            _apiClient = apiClient;
            _wsService = wsService;
            _wsService.GroupMemberLeft += OnMemberLeft;
        }

        public async Task JoinAsync()
        {
            try
            {
                var result = await _apiClient.PostDataAsync<JoinCallResponse>(
                    $"/api/groups/{GroupId}/call/join", new { callId = CallId });
                if (result == null) return;

                GroupName = result.GroupName;
                Participants = new ObservableCollection<CallParticipant>(
                    result.Participants.Select(p => new CallParticipant
                    {
                        UserId = p.UserId,
                        DisplayName = p.DisplayName,
                        IsMuted = p.IsMuted,
                    }));

                // Build LiveKit WebView URL
                if (!string.IsNullOrEmpty(result.Token) && !string.IsNullOrEmpty(result.LivekitUrl))
                {
                    var token = Uri.EscapeDataString(result.Token);
                    var room = Uri.EscapeDataString(result.RoomName ?? "");
                    var videoParam = IsVideo ? "" : "&audioOnly=true";
                    LiveKitWebViewUrl = $"{result.LivekitUrl}/call-client?token={token}&room={room}{videoParam}";
                }

                _callStarted = DateTime.UtcNow;
                _durationTimer = new System.Timers.Timer(1000);
                _durationTimer.Elapsed += (_, _) =>
                {
                    var elapsed = DateTime.UtcNow - _callStarted;
                    MainThread.BeginInvokeOnMainThread(() =>
                        CallDuration = elapsed.ToString(@"mm\:ss"));
                };
                _durationTimer.Start();
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
        }

        [RelayCommand]
        private void ToggleMute() => IsMuted = !IsMuted;

        [RelayCommand]
        private void ToggleCamera() => IsCameraOff = !IsCameraOff;

        [RelayCommand]
        private async Task EndCallAsync()
        {
            try
            {
                await _apiClient.PostVoidAsync($"/api/groups/{GroupId}/call/end", new { callId = CallId });
            }
            catch { }
            await Shell.Current.GoToAsync("..");
        }

        private void OnMemberLeft(string groupId, string userId)
        {
            if (groupId != GroupId) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var participant = Participants.FirstOrDefault(p => p.UserId == userId);
                if (participant != null)
                    Participants.Remove(participant);
            });
        }

        public void Dispose()
        {
            _durationTimer?.Stop();
            _durationTimer?.Dispose();
            _wsService.GroupMemberLeft -= OnMemberLeft;
        }

        private class JoinCallResponse
        {
            public string GroupName { get; set; } = string.Empty;
            public string Token { get; set; } = "";
            public string RoomName { get; set; } = "";
            public string LivekitUrl { get; set; } = "";
            public List<ParticipantDto> Participants { get; set; } = new();
        }

        private class ParticipantDto
        {
            public string UserId { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public bool IsMuted { get; set; }
        }
    }

    public class CallParticipant
    {
        public string UserId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool IsMuted { get; set; }
        public string Initials => string.Concat(DisplayName.Split(' ').Select(w => w.FirstOrDefault()).Take(2)).ToUpper();
    }
}
