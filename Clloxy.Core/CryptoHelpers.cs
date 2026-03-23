using System.Security.Cryptography;
using System.Text;

namespace Clloxy.Services
{
    /// <summary>
    /// Shared symmetric crypto helpers: AES-256-GCM, HKDF-SHA256, HMAC-SHA256, Double-Ratchet step.
    /// </summary>
    public static class CryptoHelpers
    {
        public static byte[] GenerateAes256Key() => RandomNumberGenerator.GetBytes(32);
        public static byte[] RandomBytes(int count) => RandomNumberGenerator.GetBytes(count);

        /// <summary>Encrypts with AES-256-GCM. Output = 12-byte nonce || ciphertext || 16-byte tag.</summary>
        public static byte[] AesGcmEncrypt(byte[] plaintext, byte[] key)
        {
            using var aes = new AesGcm(key, tagSizeInBytes: 16);
            var nonce = RandomBytes(AesGcm.NonceByteSizes.MinSize); // 12 bytes
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16];
            aes.Encrypt(nonce, plaintext, ciphertext, tag);
            return [.. nonce, .. ciphertext, .. tag];
        }

        /// <summary>Decrypts AES-256-GCM output produced by AesGcmEncrypt.</summary>
        public static byte[] AesGcmDecrypt(byte[] combined, byte[] key)
        {
            if (combined.Length < 28)
                throw new ArgumentException("Combined buffer too short (min 28 bytes: 12 nonce + 0 ciphertext + 16 tag)", nameof(combined));
            using var aes = new AesGcm(key, tagSizeInBytes: 16);
            var nonce = combined[..12];
            var tag = combined[^16..];
            var ciphertext = combined[12..^16];
            var plaintext = new byte[ciphertext.Length];
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }

        /// <summary>HKDF-SHA256: extract (zero-salt) then expand. Returns 32 bytes.</summary>
        public static byte[] HkdfSha256(byte[] ikm, string info)
        {
            var prk = HMACSHA256.HashData(new byte[32], ikm); // extract with zero-salt (RFC 5869)
            var infoBytes = Encoding.UTF8.GetBytes(info + '\x01'); // T(1)
            return HMACSHA256.HashData(prk, infoBytes); // always 32 bytes
        }

        public static byte[] HmacSha256(byte[] key, byte[] data) =>
            HMACSHA256.HashData(key, data);

        /// <summary>
        /// One step of the Double Ratchet chain key ratchet.
        /// Returns (messageKey, nextChainKey).
        /// </summary>
        public static (byte[] MessageKey, byte[] NextChainKey) RatchetStep(byte[] chainKey)
        {
            var messageKey = HkdfSha256(chainKey, "WhisperMessageKeys");
            var nextChainKey = HkdfSha256(chainKey, "WhisperChainKey");
            return (messageKey, nextChainKey);
        }

        public static byte[] Concat(params byte[][] arrays) =>
            arrays.SelectMany(a => a).ToArray();
    }
}
