using System.Text;
using Clloxy.Services; // CryptoHelpers

namespace Clloxy.Core
{
    /// <summary>
    /// Pure-math X3DH key agreement and Double Ratchet message encryption.
    /// Extracted from SignalProtocolService for unit testability.
    /// No I/O, no storage — all state is passed as parameters.
    /// </summary>
    /// <remarks>
    /// Only the symmetric KDF chain (inner ratchet) is implemented here for unit testability.
    /// The DH ratchet (outer ratchet providing break-in recovery) is implemented in
    /// <see cref="Clloxy.Services.SignalProtocolService"/> which has session state and storage.
    /// </remarks>
    public static class X3DHHelper
    {
        private static readonly byte[] InfoX3DH = Encoding.UTF8.GetBytes("LinkUp X3DH v1");
        private static readonly byte[] InfoRatchet = Encoding.UTF8.GetBytes("LinkUp Ratchet");

        /// <summary>
        /// HKDF salt per Signal X3DH spec section 2.2: 32 bytes of 0xFF for X25519.
        /// </summary>
        private static readonly byte[] X3DHSalt = Enumerable.Repeat((byte)0xFF, 32).ToArray();

        /// <summary>
        /// Alice (sender) side of X3DH. Returns (masterSecret[0..31], ephemeralPublicKey).
        /// masterSecret is the 32-byte root key for the Double Ratchet.
        /// </summary>
        public static (byte[] MasterSecret, byte[] EphemeralPub) X3DHInitiate(
            byte[] aliceIdPriv,         // Alice's identity X25519 private key
            byte[] bobIdPub,            // Bob's identity X25519 public key
            byte[] bobSignedPreKeyPub,  // Bob's signed pre-key X25519 public key
            byte[]? bobOneTimePub = null // optional one-time pre-key
        )
        {
            var ek = SignalCrypto.GenerateX25519KeyPair(); // ephemeral key

            var dh1 = SignalCrypto.X25519Agreement(aliceIdPriv, bobSignedPreKeyPub); // DH(IK_A, SPK_B)
            var dh2 = SignalCrypto.X25519Agreement(ek.PrivateKey, bobIdPub);         // DH(EK_A, IK_B)
            var dh3 = SignalCrypto.X25519Agreement(ek.PrivateKey, bobSignedPreKeyPub); // DH(EK_A, SPK_B)

            byte[] concat;
            if (bobOneTimePub != null)
            {
                var dh4 = SignalCrypto.X25519Agreement(ek.PrivateKey, bobOneTimePub); // DH(EK_A, OPK_B)
                concat = Concat(dh1, dh2, dh3, dh4);
            }
            else
            {
                concat = Concat(dh1, dh2, dh3);
            }

            var masterSecret = SignalCrypto.HkdfSha256(concat, X3DHSalt, InfoX3DH, 32);
            return (masterSecret, ek.PublicKey);
        }

        /// <summary>
        /// Bob (receiver) side of X3DH. Returns the same masterSecret as X3DHInitiate.
        /// </summary>
        public static byte[] X3DHRespond(
            byte[] bobIdPriv,           // Bob's identity X25519 private key
            byte[] bobSignedPreKeyPriv, // Bob's signed pre-key X25519 private key
            byte[] aliceIdPub,          // Alice's identity X25519 public key (from X3DH header)
            byte[] aliceEphemeralPub,   // Alice's ephemeral X25519 public key (from X3DH header)
            byte[]? bobOneTimePriv = null // optional one-time pre-key private
        )
        {
            var dh1 = SignalCrypto.X25519Agreement(bobSignedPreKeyPriv, aliceIdPub);   // DH(SPK_B, IK_A)
            var dh2 = SignalCrypto.X25519Agreement(bobIdPriv, aliceEphemeralPub);       // DH(IK_B, EK_A)
            var dh3 = SignalCrypto.X25519Agreement(bobSignedPreKeyPriv, aliceEphemeralPub); // DH(SPK_B, EK_A)

            byte[] concat;
            if (bobOneTimePriv != null)
            {
                var dh4 = SignalCrypto.X25519Agreement(bobOneTimePriv, aliceEphemeralPub); // DH(OPK_B, EK_A)
                concat = Concat(dh1, dh2, dh3, dh4);
            }
            else
            {
                concat = Concat(dh1, dh2, dh3);
            }

            return SignalCrypto.HkdfSha256(concat, X3DHSalt, InfoX3DH, 32);
        }

        /// <summary>
        /// Encrypts one message using the Double Ratchet symmetric-key ratchet.
        /// Format: nonce(12) || ciphertext || tag(16) (AES-256-GCM via CryptoHelpers).
        /// Returns (ciphertext, nextChainKey) — caller must store nextChainKey for next message.
        /// </summary>
        public static (byte[] Ciphertext, byte[] NextChainKey) RatchetEncrypt(
            byte[] chainKey, byte[] plaintext)
        {
            var msgKey = HMACSHA256Bytes(chainKey, new byte[] { 0x01 });
            var nextCk = HMACSHA256Bytes(chainKey, new byte[] { 0x02 });
            var ciphertext = CryptoHelpers.AesGcmEncrypt(plaintext, msgKey[..32]);
            return (ciphertext, nextCk);
        }

        /// <summary>
        /// Decrypts one message produced by RatchetEncrypt using the matching chain key.
        /// </summary>
        public static (byte[] Plaintext, byte[] NextChainKey) RatchetDecrypt(
            byte[] chainKey, byte[] ciphertext)
        {
            var msgKey = HMACSHA256Bytes(chainKey, new byte[] { 0x01 });
            var nextCk = HMACSHA256Bytes(chainKey, new byte[] { 0x02 });
            var plaintext = CryptoHelpers.AesGcmDecrypt(ciphertext, msgKey[..32]);
            return (plaintext, nextCk);
        }

        private static byte[] Concat(params byte[][] arrays) =>
            arrays.SelectMany(a => a).ToArray();

        private static byte[] HMACSHA256Bytes(byte[] key, byte[] data) =>
            System.Security.Cryptography.HMACSHA256.HashData(key, data);
    }
}
