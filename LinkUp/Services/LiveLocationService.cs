using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    /// <summary>
    /// Manages live location sharing sessions.
    /// Coordinates are sent server-side as a documented E2EE exception (see plan Phase 6).
    /// </summary>
    public class LiveLocationService
    {
        private readonly WebSocketService _wsService;
        private System.Timers.Timer? _timer;
        private string? _activeLocationId;

        public LiveLocationService(WebSocketService wsService)
        {
            _wsService = wsService;
        }

        public bool IsSharing => _activeLocationId != null;

        public async Task StartAsync(string locationId)
        {
            _activeLocationId = locationId;
            await _wsService.SendFrameAsync("location:start", new { locationId });
            await SendUpdateAsync();

            _timer = new System.Timers.Timer(5000);
            _timer.Elapsed += async (_, _) => await SendUpdateAsync();
            _timer.Start();
        }

        public void Stop()
        {
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;

            if (_activeLocationId != null)
            {
                var locationId = _activeLocationId;
                _activeLocationId = null;
                Task.Run(() => _wsService.SendFrameAsync("location:stop", new { locationId }));
            }
        }

        private async Task SendUpdateAsync()
        {
            if (_activeLocationId == null) return;
            try
            {
                var location = await Geolocation.Default.GetLocationAsync(
                    new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(4)));
                if (location == null) return;

                await _wsService.SendFrameAsync("location:update", new
                {
                    locationId = _activeLocationId,
                    latitude = location.Latitude,
                    longitude = location.Longitude,
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LiveLocation] update error: {ex.Message}");
            }
        }
    }
}
