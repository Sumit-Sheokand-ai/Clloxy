using System.Security.Cryptography;

namespace Clloxy.Services
{
    /// <summary>
    /// Encrypts/decrypts voice notes and media files using AES-256-GCM.
    /// The mediaKey is derived per-file and travels ONLY inside the E2EE Signal message.
    /// The server stores opaque encrypted bytes only.
    /// </summary>
    public class MediaEncryptionService
    {
        // Key derivation labels (matching WhatsApp/Signal media key derivation)
        private const string CipherKeyLabel = "WhisperMediaCipherKey";
        private const string MacKeyLabel = "WhisperMediaMacKey";
        private const string IvLabel = "WhisperMediaIV";

        /// <summary>
        /// Encrypt a media file. Returns encrypted bytes and the random mediaKey.
        /// </summary>
        public async Task<(byte[] encryptedBytes, byte[] mediaKey)> EncryptAsync(byte[] plaintext)
        {
            var mediaKey = RandomNumberGenerator.GetBytes(32);

            var cipherKey = HkdfDerive(mediaKey, CipherKeyLabel, 32);
            var macKey = HkdfDerive(mediaKey, MacKeyLabel, 32);
            var iv = HkdfDerive(mediaKey, IvLabel, 12);

            // AES-256-GCM encrypt
            byte[] ciphertext;
            byte[] authTag;
            using (var aes = new AesGcm(cipherKey, AesGcm.TagByteSizes.MaxSize))
            {
                ciphertext = new byte[plaintext.Length];
                authTag = new byte[16];
                aes.Encrypt(iv, plaintext, ciphertext, authTag);
            }

            // Append HMAC-SHA256(macKey, ciphertext)
            var mac = HMACSHA256.HashData(macKey, ciphertext);

            // Format: IV(12) + ciphertext + authTag(16) + mac(32)
            var result = new byte[iv.Length + ciphertext.Length + authTag.Length + mac.Length];
            var offset = 0;
            Buffer.BlockCopy(iv, 0, result, offset, iv.Length); offset += iv.Length;
            Buffer.BlockCopy(ciphertext, 0, result, offset, ciphertext.Length); offset += ciphertext.Length;
            Buffer.BlockCopy(authTag, 0, result, offset, authTag.Length); offset += authTag.Length;
            Buffer.BlockCopy(mac, 0, result, offset, mac.Length);

            return await Task.FromResult((result, mediaKey));
        }

        /// <summary>
        /// Decrypt media. Throws if HMAC verification fails.
        /// Returns plaintext WITHOUT writing to disk — caller must stream to player and discard.
        /// </summary>
        public async Task<byte[]> DecryptAsync(byte[] encryptedBytes, byte[] mediaKey)
        {
            const int IvLength = 12;
            const int AuthTagLength = 16;
            const int MacLength = 32;

            if (encryptedBytes.Length < IvLength + AuthTagLength + MacLength)
                throw new CryptographicException("Invalid encrypted payload: too short");

            var macOffset = encryptedBytes.Length - MacLength;
            var authTagOffset = macOffset - AuthTagLength;
            var ciphertextLength = authTagOffset - IvLength;

            var iv = encryptedBytes[..IvLength];
            var ciphertext = encryptedBytes[IvLength..authTagOffset];
            var authTag = encryptedBytes[authTagOffset..macOffset];
            var storedMac = encryptedBytes[macOffset..];

            var cipherKey = HkdfDerive(mediaKey, CipherKeyLabel, 32);
            var macKey = HkdfDerive(mediaKey, MacKeyLabel, 32);

            // Verify HMAC first (authenticate before decrypt)
            var expectedMac = HMACSHA256.HashData(macKey, ciphertext);
            if (!CryptographicOperations.FixedTimeEquals(storedMac, expectedMac))
                throw new CryptographicException("HMAC verification failed: media integrity compromised");

            var plaintext = new byte[ciphertextLength];
            using var aes = new AesGcm(cipherKey, AesGcm.TagByteSizes.MaxSize);
            aes.Decrypt(iv, ciphertext, authTag, plaintext);

            return await Task.FromResult(plaintext);
        }

        private static byte[] HkdfDerive(byte[] key, string label, int length)
        {
            var labelBytes = System.Text.Encoding.UTF8.GetBytes(label);
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, key, length, info: labelBytes);
        }
    }
}
