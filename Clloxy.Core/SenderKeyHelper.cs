using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Clloxy.Services; // CryptoHelpers

namespace Clloxy.Core
{
    /// <summary>
    /// Pure-math Signal Sender Key group message encryption.
    /// Format: IV(16) || ciphertext || MAC(32).
    /// Separate cipher key and MAC key derived via HKDF from the message key.
    /// </summary>
    public static class SenderKeyHelper
    {
        /// <summary>
        /// Encrypts a group message using Sender Key ratchet.
        /// Output format: IV(16) || AES-CBC-ciphertext || HMAC-SHA256-MAC(32).
        /// Returns (ciphertext, nextChainKey).
        /// </summary>
        public static (byte[] Payload, byte[] NextChainKey) EncryptGroupMessage(
            byte[] chainKey, byte[] plaintext)
        {
            // Ratchet: msgKey = HMAC(chainKey, 0x01), nextCk = HMAC(chainKey, 0x02)
            var msgKey = HMACSHA256.HashData(chainKey, new byte[] { 0x01 });
            var nextCk = HMACSHA256.HashData(chainKey, new byte[] { 0x02 });

            // Derive separate cipher key and MAC key from msgKey via HKDF
            var cipherKey = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupCipherKey");
            var macKey    = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupMacKey");

            // AES-256-CBC encrypt
            var iv = RandomNumberGenerator.GetBytes(16);
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = cipherKey;
            aes.IV = iv;
            using var encryptor = aes.CreateEncryptor();
            var ciphertext = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);

            // HMAC-SHA256 MAC over IV || ciphertext
            var mac = CryptoHelpers.HmacSha256(macKey, Concat(iv, ciphertext));

            return (Concat(iv, ciphertext, mac), nextCk);
        }

        /// <summary>
        /// Decrypts a group message produced by EncryptGroupMessage.
        /// Throws <see cref="CryptographicException"/> if MAC verification fails.
        /// Returns (plaintext, nextChainKey).
        /// </summary>
        public static (byte[] Plaintext, byte[] NextChainKey) DecryptGroupMessage(
            byte[] chainKey, byte[] payload)
        {
            if (payload.Length < 16 + 16 + 32) // IV(16) + min AES block(16) + MAC(32)
                throw new ArgumentException("Payload too short", nameof(payload));

            var iv = payload[..16];
            var mac = payload[^32..];
            var ciphertext = payload[16..^32];

            var msgKey = HMACSHA256.HashData(chainKey, new byte[] { 0x01 });
            var nextCk = HMACSHA256.HashData(chainKey, new byte[] { 0x02 });

            var cipherKey = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupCipherKey");
            var macKey    = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupMacKey");

            // Verify MAC (constant-time)
            var expectedMac = CryptoHelpers.HmacSha256(macKey, Concat(iv, ciphertext));
            if (!CryptographicOperations.FixedTimeEquals(expectedMac, mac))
                throw new CryptographicException("Group message MAC verification failed");

            // AES-256-CBC decrypt
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = cipherKey;
            aes.IV = iv;
            using var decryptor = aes.CreateDecryptor();
            var plaintext = decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);

            return (plaintext, nextCk);
        }

        private static byte[] Concat(params byte[][] arrays) =>
            arrays.SelectMany(a => a).ToArray();
    }
}
