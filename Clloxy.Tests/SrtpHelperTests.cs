using Clloxy.Core;
using Xunit;

namespace Clloxy.Tests;

public class SrtpHelperTests
{
    [Fact]
    public void GenerateAndEncryptSrtpSecret_Returns32ByteSecret()
    {
        var device1 = SignalCrypto.GenerateX25519KeyPair();
        var (srtpSecret, _) = SrtpHelper.GenerateAndEncryptSrtpSecret(
            new[] { device1.PublicKey });

        Assert.Equal(32, srtpSecret.Length);
    }

    [Fact]
    public void GenerateAndEncryptSrtpSecret_ProducesOnePayloadPerDevice()
    {
        var device1 = SignalCrypto.GenerateX25519KeyPair();
        var device2 = SignalCrypto.GenerateX25519KeyPair();

        var (_, ciphertexts) = SrtpHelper.GenerateAndEncryptSrtpSecret(
            new[] { device1.PublicKey, device2.PublicKey });

        Assert.Equal(2, ciphertexts.Count);
    }

    [Fact]
    public void GenerateAndEncryptSrtpSecret_DifferentDevices_DifferentCiphertexts()
    {
        var device1 = SignalCrypto.GenerateX25519KeyPair();
        var device2 = SignalCrypto.GenerateX25519KeyPair();

        var (_, ciphertexts) = SrtpHelper.GenerateAndEncryptSrtpSecret(
            new[] { device1.PublicKey, device2.PublicKey });

        Assert.NotEqual(ciphertexts[0], ciphertexts[1]);
    }

    [Fact]
    public void DecryptSrtpSecret_DeviceCanDecryptOwnPayload()
    {
        var device1 = SignalCrypto.GenerateX25519KeyPair();
        var device2 = SignalCrypto.GenerateX25519KeyPair();

        var (srtpSecret, ciphertexts) = SrtpHelper.GenerateAndEncryptSrtpSecret(
            new[] { device1.PublicKey, device2.PublicKey });

        var decrypted1 = SrtpHelper.DecryptSrtpSecret(ciphertexts[0], device1.PrivateKey);
        var decrypted2 = SrtpHelper.DecryptSrtpSecret(ciphertexts[1], device2.PrivateKey);

        Assert.Equal(srtpSecret, decrypted1);
        Assert.Equal(srtpSecret, decrypted2);
    }

    [Fact]
    public void DecryptSrtpSecret_WrongDeviceKey_ThrowsCryptographicException()
    {
        var device1 = SignalCrypto.GenerateX25519KeyPair();
        var device2 = SignalCrypto.GenerateX25519KeyPair();

        var (_, ciphertexts) = SrtpHelper.GenerateAndEncryptSrtpSecret(
            new[] { device1.PublicKey });

        // Device2 tries to decrypt device1's payload
        // AuthenticationTagMismatchException is a subclass of CryptographicException
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() =>
            SrtpHelper.DecryptSrtpSecret(ciphertexts[0], device2.PrivateKey));
    }
}
