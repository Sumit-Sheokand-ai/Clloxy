// Test-project copy of Clloxy/Services/CryptoHelpers.cs for unit testing
// (MAUI project can't be referenced from a plain xunit project due to platform targets)
using System.Security.Cryptography;
using System.Text;

public static class CryptoHelpers
{
    public static byte[] GenerateAes256Key() => RandomNumberGenerator.GetBytes(32);
    public static byte[] RandomBytes(int count) => RandomNumberGenerator.GetBytes(count);

    public static byte[] AesGcmEncrypt(byte[] plaintext, byte[] key)
    {
        using var aes = new AesGcm(key, tagSizeInBytes: 16);
        var nonce = RandomBytes(AesGcm.NonceByteSizes.MinSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        aes.Encrypt(nonce, plaintext, ciphertext, tag);
        return [.. nonce, .. ciphertext, .. tag];
    }

    public static byte[] AesGcmDecrypt(byte[] combined, byte[] key)
    {
        using var aes = new AesGcm(key, tagSizeInBytes: 16);
        var nonce = combined[..12];
        var tag = combined[^16..];
        var ciphertext = combined[12..^16];
        var plaintext = new byte[ciphertext.Length];
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }

    public static byte[] HkdfSha256(byte[] ikm, string info)
    {
        var prk = HMACSHA256.HashData(new byte[32], ikm);
        var infoBytes = Encoding.UTF8.GetBytes(info + '\x01');
        return HMACSHA256.HashData(prk, infoBytes)[..32];
    }

    public static byte[] HmacSha256(byte[] key, byte[] data) =>
        HMACSHA256.HashData(key, data);

    public static (byte[] MessageKey, byte[] NextChainKey) RatchetStep(byte[] chainKey)
    {
        var messageKey = HkdfSha256(chainKey, "WhisperMessageKeys");
        var nextChainKey = HkdfSha256(chainKey, "WhisperChainKey");
        return (messageKey, nextChainKey);
    }

    public static byte[] Concat(params byte[][] arrays) =>
        arrays.SelectMany(a => a).ToArray();
}
