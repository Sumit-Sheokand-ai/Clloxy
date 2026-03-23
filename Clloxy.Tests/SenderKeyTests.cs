using System.Security.Cryptography;
using System.Text;
using Clloxy.Core;
using Clloxy.Services;
using Xunit;

namespace Clloxy.Tests;

public class SenderKeyTests
{
    [Fact]
    public void GroupMessage_RoundTrip()
    {
        var senderKey = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("hello group");

        var (payload, nextCkSender) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);
        var (decrypted, nextCkReceiver) = SenderKeyHelper.DecryptGroupMessage(senderKey, payload);

        Assert.Equal(plaintext, decrypted);
        Assert.Equal(nextCkSender, nextCkReceiver);
    }

    [Fact]
    public void GroupMessage_PayloadFormat_IVPlusCiphertextPlusMAC()
    {
        var senderKey = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("test");

        var (payload, _) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);

        // IV(16) + ciphertext (PKCS7-padded, so at least 16 bytes) + MAC(32) = at least 64
        Assert.True(payload.Length >= 64, $"Payload too short: {payload.Length}");
        // MAC is last 32 bytes
        Assert.Equal(32, payload[^32..].Length);
    }

    [Fact]
    public void GroupMessage_TamperedPayload_ThrowsCryptographicException()
    {
        var senderKey = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("tamper test");

        var (payload, _) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);
        payload[20] ^= 0xFF; // tamper one byte in the ciphertext

        Assert.Throws<CryptographicException>(() =>
            SenderKeyHelper.DecryptGroupMessage(senderKey, payload));
    }

    [Fact]
    public void GroupMessage_ChainAdvances_MultipleMessages()
    {
        var chainKey = CryptoHelpers.GenerateAes256Key();
        var msg1 = Encoding.UTF8.GetBytes("message 1");
        var msg2 = Encoding.UTF8.GetBytes("message 2");

        // Sender encrypts two messages
        var (ct1, ck1) = SenderKeyHelper.EncryptGroupMessage(chainKey, msg1);
        var (ct2, ck2) = SenderKeyHelper.EncryptGroupMessage(ck1, msg2);

        // Receiver decrypts in order
        var (pt1, rck1) = SenderKeyHelper.DecryptGroupMessage(chainKey, ct1);
        var (pt2, rck2) = SenderKeyHelper.DecryptGroupMessage(rck1, ct2);

        Assert.Equal(msg1, pt1);
        Assert.Equal(msg2, pt2);
        Assert.Equal(ck2, rck2);
    }

    [Fact]
    public void GroupMessage_WrongChainKey_ThrowsCryptographicException()
    {
        var senderKey = CryptoHelpers.GenerateAes256Key();
        var wrongKey = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("secret");

        var (payload, _) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);

        Assert.Throws<CryptographicException>(() =>
            SenderKeyHelper.DecryptGroupMessage(wrongKey, payload));
    }

    [Fact]
    public void GroupMessage_TamperedIV_ThrowsCryptographicException()
    {
        var senderKey = Clloxy.Services.CryptoHelpers.GenerateAes256Key();
        var plaintext = System.Text.Encoding.UTF8.GetBytes("iv tamper test");

        var (payload, _) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);
        payload[5] ^= 0xFF; // tamper IV region (bytes 0-15)

        Assert.Throws<CryptographicException>(() =>
            SenderKeyHelper.DecryptGroupMessage(senderKey, payload));
    }

    [Fact]
    public void GroupMessage_TamperedMAC_ThrowsCryptographicException()
    {
        var senderKey = Clloxy.Services.CryptoHelpers.GenerateAes256Key();
        var plaintext = System.Text.Encoding.UTF8.GetBytes("mac tamper test");

        var (payload, _) = SenderKeyHelper.EncryptGroupMessage(senderKey, plaintext);
        payload[^1] ^= 0xFF; // tamper last byte (MAC region)

        Assert.Throws<CryptographicException>(() =>
            SenderKeyHelper.DecryptGroupMessage(senderKey, payload));
    }
}
