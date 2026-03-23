using System.Text;
using Xunit;
using Clloxy.Services;

namespace Clloxy.Tests;

public class CryptoHelpersTests
{
    [Fact]
    public void AesGcm_EncryptDecrypt_RoundTrip()
    {
        var key = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("hello world");
        var ciphertext = CryptoHelpers.AesGcmEncrypt(plaintext, key);
        var result = CryptoHelpers.AesGcmDecrypt(ciphertext, key);
        Assert.Equal("hello world", Encoding.UTF8.GetString(result));
    }

    [Fact]
    public void AesGcm_EncryptedOutput_LongerThanPlaintext()
    {
        var key = CryptoHelpers.GenerateAes256Key();
        var plaintext = new byte[100];
        var ciphertext = CryptoHelpers.AesGcmEncrypt(plaintext, key);
        // nonce(12) + ciphertext(100) + tag(16) = 128
        Assert.Equal(128, ciphertext.Length);
    }

    [Fact]
    public void Hkdf_Sha256_ProducesDeterministicOutput()
    {
        var ikm = new byte[32]; // all zeros
        var r1 = CryptoHelpers.HkdfSha256(ikm, "TestInfo");
        var r2 = CryptoHelpers.HkdfSha256(ikm, "TestInfo");
        Assert.Equal(32, r1.Length);
        Assert.Equal(r1, r2);
    }

    [Fact]
    public void Hkdf_DifferentInfo_ProducesDifferentOutput()
    {
        var ikm = new byte[32];
        var r1 = CryptoHelpers.HkdfSha256(ikm, "Info1");
        var r2 = CryptoHelpers.HkdfSha256(ikm, "Info2");
        Assert.NotEqual(r1, r2);
    }

    [Fact]
    public void RatchetStep_ProducesTwo32ByteKeys()
    {
        var chainKey = CryptoHelpers.GenerateAes256Key();
        var (msgKey, nextChainKey) = CryptoHelpers.RatchetStep(chainKey);
        Assert.Equal(32, msgKey.Length);
        Assert.Equal(32, nextChainKey.Length);
        Assert.NotEqual(msgKey, nextChainKey);
    }

    [Fact]
    public void RatchetStep_IsDeterministic()
    {
        var chainKey = new byte[32];
        var (mk1, ck1) = CryptoHelpers.RatchetStep(chainKey);
        var (mk2, ck2) = CryptoHelpers.RatchetStep(chainKey);
        Assert.Equal(mk1, mk2);
        Assert.Equal(ck1, ck2);
    }
}
