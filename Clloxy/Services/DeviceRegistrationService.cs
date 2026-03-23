using System.Security.Cryptography;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.Services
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

        /// <summary>
        /// Encrypts the last 90 days of messages as a bundle and transfers it to the specified
        /// companion device so it can bootstrap its local history after linking.
        /// </summary>
        public async Task SendHistoryBundleAsync(string companionDeviceId)
        {
            // 1. Fetch last 90 days of messages from the server
            var messages = await _apiClient.GetDataAsync<List<object>>("/api/messages?days=90");
            var bundleJson = System.Text.Json.JsonSerializer.Serialize(messages ?? []);
            var plaintext = System.Text.Encoding.UTF8.GetBytes(bundleJson);

            // 2. Encrypt bundle with a fresh AES-256-GCM key
            var bundleKey = RandomNumberGenerator.GetBytes(32);
            var nonce = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[plaintext.Length];
            var authTag = new byte[16];
            using (var aes = new AesGcm(bundleKey, AesGcm.TagByteSizes.MaxSize))
            {
                aes.Encrypt(nonce, plaintext, ciphertext, authTag);
            }

            // Format: nonce(12) + ciphertext + authTag(16)
            var encryptedBundle = new byte[nonce.Length + ciphertext.Length + authTag.Length];
            Buffer.BlockCopy(nonce, 0, encryptedBundle, 0, nonce.Length);
            Buffer.BlockCopy(ciphertext, 0, encryptedBundle, nonce.Length, ciphertext.Length);
            Buffer.BlockCopy(authTag, 0, encryptedBundle, nonce.Length + ciphertext.Length, authTag.Length);

            // 3. Get a pre-signed upload URL and upload the encrypted bundle
            var uploadUrl = await _apiClient.GetDataAsync<PresignedUrlDto>("/api/media/upload-url");
            if (uploadUrl == null)
                throw new InvalidOperationException("Could not get upload URL for history bundle");

            using var http = new System.Net.Http.HttpClient();
            var uploadResponse = await http.PutAsync(
                uploadUrl.UploadUrl,
                new System.Net.Http.ByteArrayContent(encryptedBundle));
            uploadResponse.EnsureSuccessStatusCode();

            // 4. Post the encrypted bundle key reference to the companion device
            await _apiClient.PostVoidAsync(
                $"/api/devices/{companionDeviceId}/history-bundle",
                new
                {
                    encryptedBundleKey = Convert.ToBase64String(bundleKey),
                    bundleUrl = uploadUrl.MediaId,
                });
        }

        private record PresignedUrlDto(string UploadUrl, string MediaId);

        private class PreKeyCountResponse
        {
            public int Count { get; set; }
        }
    }
}
