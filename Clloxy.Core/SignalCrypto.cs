using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Security;

namespace Clloxy.Core
{
    /// <summary>Holds an asymmetric key pair as raw byte arrays.</summary>
    public class KeyPairBytes
    {
        public byte[] PrivateKey { get; }
        public byte[] PublicKey { get; }
        public KeyPairBytes(byte[] priv, byte[] pub) { PrivateKey = priv; PublicKey = pub; }
    }

    /// <summary>
    /// Low-level Signal Protocol crypto primitives using BouncyCastle.
    /// All methods are static and stateless — suitable for unit testing.
    /// </summary>
    public static class SignalCrypto
    {
        private static readonly SecureRandom _rng = new();

        /// <summary>Generates a real Curve25519/X25519 key pair using BouncyCastle.</summary>
        public static KeyPairBytes GenerateX25519KeyPair()
        {
            var gen = new X25519KeyPairGenerator();
            gen.Init(new KeyGenerationParameters(_rng, 255));
            var pair = gen.GenerateKeyPair();
            return new KeyPairBytes(
                ((X25519PrivateKeyParameters)pair.Private).GetEncoded(),
                ((X25519PublicKeyParameters)pair.Public).GetEncoded()
            );
        }

        /// <summary>Generates a real Ed25519 signing key pair using BouncyCastle.</summary>
        public static KeyPairBytes GenerateEd25519KeyPair()
        {
            var gen = new Ed25519KeyPairGenerator();
            gen.Init(new KeyGenerationParameters(_rng, 255));
            var pair = gen.GenerateKeyPair();
            return new KeyPairBytes(
                ((Ed25519PrivateKeyParameters)pair.Private).GetEncoded(),
                ((Ed25519PublicKeyParameters)pair.Public).GetEncoded()
            );
        }

        /// <summary>Derives X25519 public key from private key bytes.</summary>
        public static byte[] X25519DerivePublic(byte[] privateKey)
        {
            var priv = new X25519PrivateKeyParameters(privateKey, 0);
            return priv.GeneratePublicKey().GetEncoded();
        }

        /// <summary>Performs X25519 Diffie-Hellman key agreement.</summary>
        public static byte[] X25519Agreement(byte[] myPrivKey, byte[] theirPubKey)
        {
            var agreement = new X25519Agreement();
            agreement.Init(new X25519PrivateKeyParameters(myPrivKey, 0));
            var shared = new byte[32];
            agreement.CalculateAgreement(new X25519PublicKeyParameters(theirPubKey, 0), shared, 0);
            return shared;
        }

        /// <summary>Signs data with Ed25519 private key. Returns 64-byte signature.</summary>
        public static byte[] Ed25519Sign(byte[] privateKey, byte[] data)
        {
            var signer = new Ed25519Signer();
            signer.Init(true, new Ed25519PrivateKeyParameters(privateKey, 0));
            signer.BlockUpdate(data, 0, data.Length);
            return signer.GenerateSignature();
        }

        /// <summary>Verifies an Ed25519 signature.</summary>
        public static bool Ed25519Verify(byte[] publicKey, byte[] data, byte[] signature)
        {
            try
            {
                var verifier = new Ed25519Signer();
                verifier.Init(false, new Ed25519PublicKeyParameters(publicKey, 0));
                verifier.BlockUpdate(data, 0, data.Length);
                return verifier.VerifySignature(signature);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.IO.IOException)
            {
                return false;
            }
        }

        /// <summary>HKDF-SHA256 key derivation (full RFC 5869 implementation with configurable output length).</summary>
        public static byte[] HkdfSha256(byte[] ikm, byte[] salt, byte[] info, int outputLen)
        {
            var hkdf = new HkdfBytesGenerator(new Sha256Digest());
            hkdf.Init(new HkdfParameters(ikm, salt, info));
            var output = new byte[outputLen];
            hkdf.GenerateBytes(output, 0, outputLen);
            return output;
        }
    }
}
