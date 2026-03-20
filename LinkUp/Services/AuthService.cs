using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    public class AuthService : IAuthService
    {
        private readonly IApiClient _apiClient;
        private readonly ISecureStorageService _secureStorage;

        public string? CurrentUserId { get; private set; }
        public string? CurrentDeviceId { get; private set; }

        public AuthService(IApiClient apiClient, ISecureStorageService secureStorage)
        {
            _apiClient = apiClient;
            _secureStorage = secureStorage;
        }

        /// <summary>Step 1: Send OTP to phone number.</summary>
        public async Task<ApiResponse<object>> RequestOtpAsync(
            string phone,
            string purpose,
            string? displayName = null)
        {
            return await _apiClient.PostAsync<object>("/api/auth/otp/request", new
            {
                phone,
                purpose,
                displayName,
            });
        }

        /// <summary>Step 2: Verify OTP and receive JWT tokens.</summary>
        public async Task<ApiResponse<OtpVerifyResponse>> VerifyOtpAsync(
            string phone,
            string code,
            string purpose,
            string? displayName = null)
        {
            var deviceId = await GetOrCreateDeviceIdAsync();

            var response = await _apiClient.PostAsync<OtpVerifyResponse>("/api/auth/otp/verify", new
            {
                phone,
                code,
                purpose,
                displayName,
                deviceId,
            });

            if (response.Success && response.Data != null)
                await PersistSessionAsync(
                    response.Data.AccessToken,
                    response.Data.RefreshToken,
                    response.Data.UserId,
                    deviceId);

            return response;
        }

        public async Task<bool> HasValidSessionAsync()
        {
            var accessToken = await _secureStorage.GetAsync(Constants.AccessTokenKey);
            var expiryStr = await _secureStorage.GetAsync(Constants.AccessExpiryKey);

            if (string.IsNullOrEmpty(accessToken))
                return false;

            if (DateTime.TryParse(expiryStr, out var expiry) && expiry > DateTime.UtcNow.AddMinutes(1))
            {
                _apiClient.SetAuthToken(accessToken);
                CurrentUserId = await _secureStorage.GetAsync("auth.user_id");
                CurrentDeviceId = await _secureStorage.GetAsync(Constants.DeviceIdKey);
                return true;
            }

            return await RefreshTokenIfNeededAsync();
        }

        public async Task<bool> RefreshTokenIfNeededAsync()
        {
            var refreshToken = await _secureStorage.GetAsync(Constants.RefreshTokenKey);
            if (string.IsNullOrEmpty(refreshToken))
                return false;

            var response = await _apiClient.PostAsync<RefreshResponse>("/api/auth/refresh", new { refreshToken });
            if (!response.Success || response.Data == null)
            {
                await ClearSessionAsync();
                return false;
            }

            var expiry = DateTime.UtcNow.AddMinutes(14);
            await _secureStorage.SetAsync(Constants.AccessTokenKey, response.Data.AccessToken);
            await _secureStorage.SetAsync(Constants.RefreshTokenKey, response.Data.RefreshToken);
            await _secureStorage.SetAsync(Constants.AccessExpiryKey, expiry.ToString("O"));

            _apiClient.SetAuthToken(response.Data.AccessToken);
            return true;
        }

        public async Task LogoutAsync()
        {
            var refreshToken = await _secureStorage.GetAsync(Constants.RefreshTokenKey);
            if (!string.IsNullOrEmpty(refreshToken))
                await _apiClient.PostAsync<object>("/api/auth/logout", new { refreshToken });

            await ClearSessionAsync();
        }

        public async Task LogoutAllDevicesAsync()
        {
            await _apiClient.PostAsync<object>("/api/auth/logout-all");
            await ClearSessionAsync();
        }

        private async Task PersistSessionAsync(
            string accessToken, string refreshToken, string userId, string deviceId)
        {
            var accessExpiry = DateTime.UtcNow.AddMinutes(14);
            var refreshExpiry = DateTime.UtcNow.AddDays(30);

            await _secureStorage.SetAsync(Constants.AccessTokenKey, accessToken);
            await _secureStorage.SetAsync(Constants.RefreshTokenKey, refreshToken);
            await _secureStorage.SetAsync(Constants.AccessExpiryKey, accessExpiry.ToString("O"));
            await _secureStorage.SetAsync(Constants.RefreshExpiryKey, refreshExpiry.ToString("O"));
            await _secureStorage.SetAsync("auth.user_id", userId);
            await _secureStorage.SetAsync(Constants.DeviceIdKey, deviceId);

            _apiClient.SetAuthToken(accessToken);
            CurrentUserId = userId;
            CurrentDeviceId = deviceId;
        }

        private async Task ClearSessionAsync()
        {
            _apiClient.ClearAuthToken();
            CurrentUserId = null;
            CurrentDeviceId = null;

            await _secureStorage.RemoveAsync(Constants.AccessTokenKey);
            await _secureStorage.RemoveAsync(Constants.RefreshTokenKey);
            await _secureStorage.RemoveAsync(Constants.AccessExpiryKey);
            await _secureStorage.RemoveAsync(Constants.RefreshExpiryKey);
            await _secureStorage.RemoveAsync("auth.user_id");
            await _secureStorage.RemoveAsync(Constants.DeviceIdKey);
        }

        private async Task<string> GetOrCreateDeviceIdAsync()
        {
            var deviceId = await _secureStorage.GetAsync(Constants.DeviceIdKey);
            if (!string.IsNullOrEmpty(deviceId)) return deviceId;

            deviceId = Guid.NewGuid().ToString();
            await _secureStorage.SetAsync(Constants.DeviceIdKey, deviceId);
            return deviceId;
        }
    }
}
