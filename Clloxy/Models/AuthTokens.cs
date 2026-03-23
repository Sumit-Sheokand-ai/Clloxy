namespace Clloxy.Models
{
    public class AuthTokens
    {
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime AccessExpiry { get; set; }
        public DateTime RefreshExpiry { get; set; }
    }

    /// <summary>Returned by POST /api/auth/otp/verify</summary>
    public class OtpVerifyResponse
    {
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
    }

    // Keep these for any existing callers
    public class RegisterResponse : OtpVerifyResponse { }
    public class LoginResponse : OtpVerifyResponse { }
    public class RefreshResponse
    {
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }
}
