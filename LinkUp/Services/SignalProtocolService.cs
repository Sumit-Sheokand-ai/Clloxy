using System.Security.Cryptography;
using LinkUp.Services.Abstractions;
using LinkUp.Database;

namespace LinkUp.Services
{
    /// <summary>
    /// Manages Signal Protocol cryptographic operations.
    /// Private keys NEVER leave SecureStorage.
    /// Session state stored in SQLCipher (encrypted local DB).
    ///
    /// Note: In production, integrate libsignal-protocol-dotnet for full
    /// Double Ratchet + X3DH implementation. This class provides the
    /// key management layer and delegates to the library for session ops.
    /// </summary>
    public class SignalProtocolService
    {
        private readonly ISecureStorageService _secureStorage;
        private readonly LocalDatabase _db;

        // In-memory cache of session state (cleared on OnSleep)
        private readonly Dictionary<string, byte[]> _sessionCache = new();

        public SignalProtocolService(ISecureStorageService secureStorage, LocalDatabase db)
        {
            _secureStorage = secureStorage;
            _db = db;
        }

        /// <summary>
        /// Generates all Signal Protocol key material on first launch.
        /// Private keys stored in SecureStorage only.
        /// Public keys returned for server registration.
        /// </summary>
        public async Task<KeyMaterial> GenerateKeysAsync()
        {
            // Generate identity key pair (Curve25519)
            var identityKeyPair = GenerateCurve25519KeyPair();
            await _secureStorage.SetAsync(Constants.IdentityPrivateKeyKey,
                Convert.ToBase64String(identityKeyPair.privateKey));

            // Generate signed pre-key
            var signedPreKeyId = 1;
            var signedPreKeyPair = GenerateCurve25519KeyPair();
            await _secureStorage.SetAsync(Constants.SignedPreKeyPrivateKeyKey,
                Convert.ToBase64String(signedPreKeyPair.privateKey));

            // Sign signed pre-key with identity key (Ed25519 signature)
            var signature = SignEdDSA(identityKeyPair.privateKey, signedPreKeyPair.publicKey);

            // Generate 100 one-time pre-keys
            var oneTimePreKeys = new List<(int keyId, byte[] publicKey, byte[] privateKey)>();
            for (int i = 0; i < Constants.OneTimePreKeyBatchSize; i++)
            {
                var otpk = GenerateCurve25519KeyPair();
                oneTimePreKeys.Add((i + 1, otpk.publicKey, otpk.privateKey));
                await _secureStorage.SetAsync($"signal.otpk_{i + 1}_private",
                    Convert.ToBase64String(otpk.privateKey));
            }

            return new KeyMaterial
            {
                RegistrationId = GenerateRegistrationId(),
                IdentityPublicKey = identityKeyPair.publicKey,
                SignedPreKeyId = signedPreKeyId,
                SignedPreKeyPublic = signedPreKeyPair.publicKey,
                SignedPreKeySignature = signature,
                OneTimePreKeys = oneTimePreKeys
                    .Select(k => new OneTimePreKeyPublic { KeyId = k.keyId, PublicKey = k.publicKey })
                    .ToList(),
            };
        }

        /// <summary>
        /// Computes safety number (Signal format: 60-digit decimal).
        /// HMAC-SHA256(SHA512(localKey||localPhone) || SHA512(remoteKey||remotePhone))
        /// </summary>
        public async Task<string> ComputeSafetyNumberAsync(
            string localPhone, string remotePhone, byte[] remoteIdentityKey)
        {
            var localIdentityPrivB64 = await _secureStorage.GetAsync(Constants.IdentityPrivateKeyKey);
            if (localIdentityPrivB64 == null) throw new InvalidOperationException("No identity key");

            var localPrivKey = Convert.FromBase64String(localIdentityPrivB64);
            var localPubKey = DerivePublicKey(localPrivKey);

            var localHash = SHA512.HashData(
                CombineBytes(localPubKey, System.Text.Encoding.UTF8.GetBytes(localPhone)));
            var remoteHash = SHA512.HashData(
                CombineBytes(remoteIdentityKey, System.Text.Encoding.UTF8.GetBytes(remotePhone)));

            var combined = CombineBytes(localHash, remoteHash);
            var mac = HMACSHA256.HashData(localPubKey, combined);

            // Convert to 60-digit decimal groups of 5
            return FormatSafetyNumber(mac);
        }

        public void ClearMemoryCaches() => _sessionCache.Clear();

        // ---- Cryptographic primitives ----

        private static (byte[] publicKey, byte[] privateKey) GenerateCurve25519KeyPair()
        {
            // In production: use libsignal or BouncyCastle for real Curve25519
            // Placeholder using ECDH with P-256 until libsignal is integrated
            using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            var privateKey = ecdh.ExportECPrivateKey();
            var publicKey = ecdh.ExportSubjectPublicKeyInfo();
            return (publicKey[^32..], privateKey[^32..]); // Use last 32 bytes as key material
        }

        private static byte[] DerivePublicKey(byte[] privateKey)
        {
            // Placeholder — replace with actual Curve25519 public key derivation
            return SHA256.HashData(privateKey);
        }

        private static byte[] SignEdDSA(byte[] privateKey, byte[] message)
        {
            // Placeholder — replace with actual Ed25519 signing
            return HMACSHA256.HashData(privateKey, message);
        }

        private static int GenerateRegistrationId()
        {
            var bytes = new byte[4];
            RandomNumberGenerator.Fill(bytes);
            return Math.Abs(BitConverter.ToInt32(bytes, 0)) % 16380 + 1;
        }

        private static byte[] CombineBytes(byte[] a, byte[] b)
        {
            var result = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, result, 0, a.Length);
            Buffer.BlockCopy(b, 0, result, a.Length, b.Length);
            return result;
        }

        private static string FormatSafetyNumber(byte[] mac)
        {
            // Convert to decimal digits, format as 12 groups of 5
            var digits = string.Concat(mac.Select(b => b.ToString("D3")));
            var truncated = digits[..60];
            return string.Join(" ", Enumerable.Range(0, 12).Select(i => truncated.Substring(i * 5, 5)));
        }
    }

    public class KeyMaterial
    {
        public int RegistrationId { get; set; }
        public byte[] IdentityPublicKey { get; set; } = Array.Empty<byte>();
        public int SignedPreKeyId { get; set; }
        public byte[] SignedPreKeyPublic { get; set; } = Array.Empty<byte>();
        public byte[] SignedPreKeySignature { get; set; } = Array.Empty<byte>();
        public List<OneTimePreKeyPublic> OneTimePreKeys { get; set; } = new();
    }

    public class OneTimePreKeyPublic
    {
        public int KeyId { get; set; }
        public byte[] PublicKey { get; set; } = Array.Empty<byte>();
    }
}
