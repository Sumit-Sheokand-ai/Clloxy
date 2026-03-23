using System.Collections.Generic;
using Clloxy.Services; // CryptoHelpers

namespace Clloxy.Core
{
    /// <summary>
    /// SRTP master secret generation and per-device E2EE distribution.
    /// Each callee device receives a unique encryption of the same SRTP secret,
    /// so the server never has access to the keying material.
    /// </summary>
    public static class SrtpHelper
    {
        /// <summary>
        /// Generates a 32-byte SRTP master secret and encrypts it for each callee device
        /// using AES-256-GCM with a device-specific ephemeral key.
        /// </summary>
        /// <param name="calleeDevicePublicKeys">
        /// Each callee device's X25519 public key (from their pre-key bundle).
        /// </param>
        /// <returns>
        /// A tuple of (srtpSecret, perDeviceCiphertexts) where srtpSecret is the
        /// plaintext 32-byte secret (stored locally) and each element of perDeviceCiphertexts
        /// is AES-GCM-encrypted srtpSecret using a device-specific ECDH shared secret.
        /// </returns>
        public static (byte[] SrtpSecret, List<byte[]> PerDeviceCiphertexts)
            GenerateAndEncryptSrtpSecret(IEnumerable<byte[]> calleeDevicePublicKeys)
        {
            var srtpSecret = CryptoHelpers.GenerateAes256Key(); // 32-byte random secret
            var ciphertexts = new List<byte[]>();

            foreach (var devicePub in calleeDevicePublicKeys)
            {
                // Generate a fresh ephemeral key pair per device
                var ephemeral = SignalCrypto.GenerateX25519KeyPair();
                // ECDH: derive per-device encryption key
                var sharedSecret = SignalCrypto.X25519Agreement(ephemeral.PrivateKey, devicePub);
                // Encrypt the SRTP secret under the device-specific key
                var encryptedSecret = CryptoHelpers.AesGcmEncrypt(srtpSecret, sharedSecret);
                // Prepend ephemeral public key so the device can reconstruct the shared secret
                // Format: ephemeralPub(32) || AES-GCM-encrypted srtpSecret
                var payload = Concat(ephemeral.PublicKey, encryptedSecret);
                ciphertexts.Add(payload);
            }

            return (srtpSecret, ciphertexts);
        }

        /// <summary>
        /// Decrypts an SRTP secret that was encrypted for this device by <see cref="GenerateAndEncryptSrtpSecret"/>.
        /// </summary>
        /// <param name="payload">The payload received: ephemeralPub(32) || AES-GCM-encrypted-secret.</param>
        /// <param name="devicePrivateKey">This device's X25519 private key.</param>
        public static byte[] DecryptSrtpSecret(byte[] payload, byte[] devicePrivateKey)
        {
            if (payload.Length < 32 + 28) // ephemeralPub(32) + min AES-GCM payload(28)
                throw new System.ArgumentException("Payload too short", nameof(payload));

            var ephemeralPub = payload[..32];
            var encryptedSecret = payload[32..];
            var sharedSecret = SignalCrypto.X25519Agreement(devicePrivateKey, ephemeralPub);
            return CryptoHelpers.AesGcmDecrypt(encryptedSecret, sharedSecret);
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            var result = new byte[a.Length + b.Length];
            a.CopyTo(result, 0);
            b.CopyTo(result, a.Length);
            return result;
        }
    }
}
