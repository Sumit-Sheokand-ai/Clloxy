using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Call
{
    public partial class CallsViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<CallLogEntry> CallLogs { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public CallsViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task LoadAsync()
        {
            IsLoading = true;
            try
            {
                var response = await _apiClient.GetDataAsync<CallHistoryResponse>("/api/calls/history");
                if (response?.Calls != null)
                {
                    CallLogs = new ObservableCollection<CallLogEntry>(
                        response.Calls.Select(c => new CallLogEntry
                        {
                            Id = c.Id,
                            PeerId = c.PeerId,
                            PeerName = c.PeerName,
                            PeerAvatarUrl = c.PeerAvatarUrl,
                            IsIncoming = c.IsIncoming,
                            IsVideo = c.IsVideo,
                            IsMissed = c.IsMissed,
                            StartedAt = c.StartedAt,
                            DurationSeconds = c.DurationSeconds,
                        }));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Calls] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task CallBackAsync(CallLogEntry call)
        {
            if (call.IsVideo)
                await Shell.Current.GoToAsync($"VideoCall?peerId={call.PeerId}&peerName={Uri.EscapeDataString(call.PeerName)}");
            else
                await Shell.Current.GoToAsync($"VoiceCall?peerId={call.PeerId}&peerName={Uri.EscapeDataString(call.PeerName)}");
        }

        private class CallHistoryResponse
        {
            public List<CallDto> Calls { get; set; } = new();
            public string? NextCursor { get; set; }
        }

        private class CallDto
        {
            public string Id { get; set; } = string.Empty;
            public string PeerId { get; set; } = string.Empty;
            public string PeerName { get; set; } = string.Empty;
            public string? PeerAvatarUrl { get; set; }
            public bool IsIncoming { get; set; }
            public bool IsVideo { get; set; }
            public bool IsMissed { get; set; }
            public DateTime StartedAt { get; set; }
            public int? DurationSeconds { get; set; }
        }
    }
}
