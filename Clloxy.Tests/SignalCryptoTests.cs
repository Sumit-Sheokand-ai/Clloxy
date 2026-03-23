using Clloxy.Services;
using System.Text;
using Xunit;

namespace Clloxy.Tests;

public class SignalCryptoTests
{
    [Fact]
    public void GenerateX25519KeyPair_Returns32ByteKeys()
    {
        var kp = SignalCrypto.GenerateX25519KeyPair();
        Assert.Equal(32, kp.PublicKey.Length);
        Assert.Equal(32, kp.PrivateKey.Length);
    }

    [Fact]
    public void GenerateEd25519KeyPair_Returns32BytePublicKey_And32BytePrivateKey()
    {
        var kp = SignalCrypto.GenerateEd25519KeyPair();
        Assert.Equal(32, kp.PublicKey.Length);
        // Ed25519 private key in BouncyCastle is 32-byte seed (not expanded)
        Assert.True(kp.PrivateKey.Length == 32 || kp.PrivateKey.Length == 64);
    }

    [Fact]
    public void X25519Agreement_BothSidesDeriveSameSecret()
    {
        var alice = SignalCrypto.GenerateX25519KeyPair();
        var bob = SignalCrypto.GenerateX25519KeyPair();
        var aliceShared = SignalCrypto.X25519Agreement(alice.PrivateKey, bob.PublicKey);
        var bobShared = SignalCrypto.X25519Agreement(bob.PrivateKey, alice.PublicKey);
        Assert.Equal(32, aliceShared.Length);
        Assert.Equal(aliceShared, bobShared);
    }

    [Fact]
    public void Ed25519Sign_Verify_RoundTrip()
    {
        var kp = SignalCrypto.GenerateEd25519KeyPair();
        var message = Encoding.UTF8.GetBytes("test message");
        var sig = SignalCrypto.Ed25519Sign(kp.PrivateKey, message);
        Assert.Equal(64, sig.Length);
        Assert.True(SignalCrypto.Ed25519Verify(kp.PublicKey, message, sig));
    }

    [Fact]
    public void Ed25519Verify_ReturnsFalse_ForTamperedMessage()
    {
        var kp = SignalCrypto.GenerateEd25519KeyPair();
        var message = Encoding.UTF8.GetBytes("test message");
        var sig = SignalCrypto.Ed25519Sign(kp.PrivateKey, message);
        var tampered = Encoding.UTF8.GetBytes("tampered message");
        Assert.False(SignalCrypto.Ed25519Verify(kp.PublicKey, tampered, sig));
    }

    [Fact]
    public void HkdfSha256_ProducesDeterministicOutput()
    {
        var ikm = new byte[32];
        var salt = new byte[32];
        var info = Encoding.UTF8.GetBytes("SignalTest");
        var r1 = SignalCrypto.HkdfSha256(ikm, salt, info, 32);
        var r2 = SignalCrypto.HkdfSha256(ikm, salt, info, 32);
        Assert.Equal(32, r1.Length);
        Assert.Equal(r1, r2);
    }
}
