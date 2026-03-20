using Plugin.Fingerprint;
using Plugin.Fingerprint.Abstractions;

namespace LinkUp.Services
{
    /// <summary>
    /// Wraps Plugin.Fingerprint to provide biometric / PIN authentication.
    /// Called by App.xaml.cs on resume after 30s app lock.
    /// </summary>
    public class BiometricService
    {
        public async Task<bool> IsAvailableAsync()
        {
            return await CrossFingerprint.Current.IsAvailableAsync(allowAlternativeAuthentication: true);
        }

        /// <summary>
        /// Prompt the user for biometric or PIN/pattern fallback.
        /// Returns true if authentication succeeded.
        /// </summary>
        public async Task<bool> AuthenticateAsync(string reason = "Unlock LinkUp")
        {
            var config = new AuthenticationRequestConfiguration(
                title: "LinkUp",
                reason: reason)
            {
                FallbackTitle = "Use PIN",
                AllowAlternativeAuthentication = true,
                CancelTitle = "Cancel",
            };

            var result = await CrossFingerprint.Current.AuthenticateAsync(config);
            return result.Authenticated;
        }
    }
}
