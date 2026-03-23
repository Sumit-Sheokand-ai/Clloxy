using System.Text;
using Clloxy.Core;
using Clloxy.Services;
using Xunit;

namespace Clloxy.Tests;

public class X3DHTests
{
    [Fact]
    public void X3DH_BothSidesDeriveSameSharedSecret_WithoutOPK()
    {
        // Alice's keys
        var aliceId = SignalCrypto.GenerateX25519KeyPair();
        // Bob's keys
        var bobId = SignalCrypto.GenerateX25519KeyPair();
        var bobSpk = SignalCrypto.GenerateX25519KeyPair(); // signed pre-key

        // Alice initiates
        var (aliceMaster, aliceEk) = X3DHHelper.X3DHInitiate(
            aliceId.PrivateKey, bobId.PublicKey, bobSpk.PublicKey);

        // Bob responds
        var bobMaster = X3DHHelper.X3DHRespond(
            bobId.PrivateKey, bobSpk.PrivateKey,
            aliceId.PublicKey, aliceEk);

        Assert.Equal(32, aliceMaster.Length);
        Assert.Equal(aliceMaster, bobMaster);
    }

    [Fact]
    public void X3DH_BothSidesDeriveSameSharedSecret_WithOPK()
    {
        var aliceId = SignalCrypto.GenerateX25519KeyPair();
        var bobId = SignalCrypto.GenerateX25519KeyPair();
        var bobSpk = SignalCrypto.GenerateX25519KeyPair();
        var bobOpk = SignalCrypto.GenerateX25519KeyPair(); // one-time pre-key

        var (aliceMaster, aliceEk) = X3DHHelper.X3DHInitiate(
            aliceId.PrivateKey, bobId.PublicKey, bobSpk.PublicKey, bobOpk.PublicKey);

        var bobMaster = X3DHHelper.X3DHRespond(
            bobId.PrivateKey, bobSpk.PrivateKey,
            aliceId.PublicKey, aliceEk, bobOpk.PrivateKey);

        Assert.Equal(32, aliceMaster.Length);
        Assert.Equal(aliceMaster, bobMaster);
    }

    [Fact]
    public void X3DH_DifferentIdentityKeys_ProduceDifferentSecrets()
    {
        var aliceId = SignalCrypto.GenerateX25519KeyPair();
        var bobId = SignalCrypto.GenerateX25519KeyPair();
        var bobSpk = SignalCrypto.GenerateX25519KeyPair();
        var eveId = SignalCrypto.GenerateX25519KeyPair();

        var (aliceMaster, aliceEk) = X3DHHelper.X3DHInitiate(
            aliceId.PrivateKey, bobId.PublicKey, bobSpk.PublicKey);

        // Eve tries to respond — different identity key should produce different secret
        var eveMaster = X3DHHelper.X3DHRespond(
            eveId.PrivateKey, bobSpk.PrivateKey, aliceId.PublicKey, aliceEk);

        Assert.NotEqual(aliceMaster, eveMaster);
    }

    [Fact]
    public void DoubleRatchet_RoundTrip_SingleMessage()
    {
        var chainKey = CryptoHelpers.GenerateAes256Key();
        var plaintext = Encoding.UTF8.GetBytes("hello ratchet");

        var (ciphertext, nextCkSender) = X3DHHelper.RatchetEncrypt(chainKey, plaintext);
        var (decrypted, nextCkReceiver) = X3DHHelper.RatchetDecrypt(chainKey, ciphertext);

        Assert.Equal(plaintext, decrypted);
        Assert.Equal(nextCkSender, nextCkReceiver); // chain keys must advance identically
    }

    [Fact]
    public void DoubleRatchet_ChainAdvances_MultipleMessages()
    {
        var chainKey = CryptoHelpers.GenerateAes256Key();
        var msg1 = Encoding.UTF8.GetBytes("message 1");
        var msg2 = Encoding.UTF8.GetBytes("message 2");

        // Encrypt two messages (sender advances chain twice)
        var (ct1, ck1) = X3DHHelper.RatchetEncrypt(chainKey, msg1);
        var (ct2, ck2) = X3DHHelper.RatchetEncrypt(ck1, msg2);

        // Decrypt in order (receiver advances chain identically)
        var (pt1, rck1) = X3DHHelper.RatchetDecrypt(chainKey, ct1);
        var (pt2, rck2) = X3DHHelper.RatchetDecrypt(rck1, ct2);

        Assert.Equal(msg1, pt1);
        Assert.Equal(msg2, pt2);
        Assert.Equal(ck2, rck2); // receiver and sender end on same chain key
    }

    [Fact]
    public void X3DH_WithOPK_ProducesDifferentSecretThanWithoutOPK()
    {
        var aliceId = Clloxy.Core.SignalCrypto.GenerateX25519KeyPair();
        var bobId = Clloxy.Core.SignalCrypto.GenerateX25519KeyPair();
        var bobSpk = Clloxy.Core.SignalCrypto.GenerateX25519KeyPair();
        var bobOpk = Clloxy.Core.SignalCrypto.GenerateX25519KeyPair();

        // Without OPK (alice uses a fresh ephemeral each time — need separate calls)
        var (masterNoOpk, _) = X3DHHelper.X3DHInitiate(
            aliceId.PrivateKey, bobId.PublicKey, bobSpk.PublicKey);

        // With OPK (same identity keys, adds OPK into the key material)
        var (masterWithOpk, __) = X3DHHelper.X3DHInitiate(
            aliceId.PrivateKey, bobId.PublicKey, bobSpk.PublicKey, bobOpk.PublicKey);

        Assert.NotEqual(masterNoOpk, masterWithOpk);
    }
}
