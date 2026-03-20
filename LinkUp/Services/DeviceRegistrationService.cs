using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    public class DeviceRegistrationService
    {
        private readonly IApiClient _apiClient;
        private readonly ISecureStorageService _secureStorage;
        private readonly SignalProtocolService _signalService;

        public DeviceRegistrationService(
            IApiClient apiClient,
            ISecureStorageService secureStorage,
            SignalProtocolService signalService)
        {
            _apiClient = apiClient;
            _secureStorage = secureStorage;
            _signalService = signalService;
        }

        public async Task<bool> IsDeviceRegisteredAsync()
        {
            return await _secureStorage.ContainsKeyAsync(Constants.IdentityPrivateKeyKey);
        }

        public async Task RegisterDeviceAsync(string? pushToken = null, string? pushPlatform = null)
        {
            // Generate Signal Protocol keys
            var keys = await _signalService.GenerateKeysAsync();

            var body = new
            {
                registrationId = keys.RegistrationId,
                identityKeyPublic = Convert.ToBase64String(keys.IdentityPublicKey),
                signedPreKeyId = keys.SignedPreKeyId,
                signedPreKeyPublic = Convert.ToBase64String(keys.SignedPreKeyPublic),
                signedPreKeySignature = Convert.ToBase64String(keys.SignedPreKeySignature),
                oneTimePreKeys = keys.OneTimePreKeys.Select(k => new
                {
                    keyId = k.KeyId,
                    publicKey = Convert.ToBase64String(k.PublicKey),
                }).ToArray(),
                pushToken,
                pushPlatform,
            };

            var response = await _apiClient.PostAsync<ApiResponse<object>>("/api/devices/register", body);
            if (!response.Success)
                throw new InvalidOperationException($"Device registration failed: {response.Error}");
        }

        public async Task<PreKeyBundle?> GetPreKeyBundleAsync(string userId)
        {
            var response = await _apiClient.GetAsync<PreKeyBundle>($"/api/devices/{userId}/prekey-bundle");
            return response.Success ? response.Data : null;
        }

        public async Task ReplenishPreKeysIfNeededAsync()
        {
            var countResponse = await _apiClient.GetAsync<PreKeyCountResponse>("/api/devices/prekeys/count");
            if (!countResponse.Success) return;

            if (countResponse.Data?.Count < Constants.LowPreKeyThreshold)
            {
                // Generate new batch
                await _signalService.GenerateKeysAsync();
                // In production: post only the new OTPKs, not the identity/signed keys
            }
        }

        private class PreKeyCountResponse
        {
            public int Count { get; set; }
        }
    }
}
