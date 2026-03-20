using LinkUp.Models;

namespace LinkUp.Services.Abstractions
{
    public interface IAuthService
    {
        // OTP-based auth (new flow)
        Task<ApiResponse<object>> RequestOtpAsync(string phone, string purpose, string? displayName = null);
        Task<ApiResponse<OtpVerifyResponse>> VerifyOtpAsync(string phone, string code, string purpose, string? displayName = null);

        // Session management
        Task<bool> HasValidSessionAsync();
        Task<bool> RefreshTokenIfNeededAsync();
        Task LogoutAsync();
        Task LogoutAllDevicesAsync();
        string? CurrentUserId { get; }
        string? CurrentDeviceId { get; }
    }
}
