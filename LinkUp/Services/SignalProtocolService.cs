using System.Security.Cryptography;
using System.Text;
using LinkUp.Database;
using LinkUp.Database.Models;
using LinkUp.Services.Abstractions;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Macs;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Security;

namespace LinkUp.Services
{
    /// <summary>
    /// Signal Protocol cryptographic operations using BouncyCastle.Cryptography v2.4+.
    /// Implements: Curve25519 (X25519), Ed25519, HKDF-SHA256, X3DH, Double Ratchet, Sender Keys.
    /// Private keys NEVER leave SecureStorage. Session state in SQLCipher.
    /// </summary>
    public class SignalProtocolService
    {
        private readonly ISecureStorageService _secureStorage;
        private readonly LocalDatabase _db;
        private static readonly SecureRandom _rng = new();

        // Cache of pairwise Double Ratchet sessions keyed by peerId
        private readonly Dictionary<string, DoubleRatchetSession> _sessionCache = new();
        // Cache of group sender key sessions keyed by groupId
        private readonly Dictionary<string, SenderKeySession> _senderKeyCache = new();

        public SignalProtocolService(ISecureStorageService secureStorage, LocalDatabase db)
        {
            _secureStorage = secureStorage;
            _db = db;
        }

        // ============================================================
        // Key Generation (Device Registration)
        // ============================================================

        /// <summary>
        /// Generates all Signal Protocol key material on first launch.
        /// Private keys stored in SecureStorage. Public keys returned for server registration.
        /// </summary>
        public async Task<KeyMaterial> GenerateKeysAsync()
        {
            // Identity key pair (X25519 for DH, Ed25519 for signing)
            var idKeyPair = GenerateX25519KeyPair();
            var signingKeyPair = GenerateEd25519KeyPair();
            await _secureStorage.SetAsync(Constants.IdentityPrivateKeyKey, Convert.ToBase64String(idKeyPair.PrivateKey));
            await _secureStorage.SetAsync("signal.identity_signing_priv", Convert.ToBase64String(signingKeyPair.PrivateKey));
            await _secureStorage.SetAsync("signal.identity_pub", Convert.ToBase64String(idKeyPair.PublicKey));

            // Signed pre-key
            var spkId = 1;
            var spkPair = GenerateX25519KeyPair();
            await _secureStorage.SetAsync(Constants.SignedPreKeyPrivateKeyKey, Convert.ToBase64String(spkPair.PrivateKey));
            var spkSig = Ed25519Sign(signingKeyPair.PrivateKey, spkPair.PublicKey);

            // 100 one-time pre-keys
            var oneTimePreKeys = new List<OneTimePreKeyPublic>();
            for (int i = 1; i <= Constants.OneTimePreKeyBatchSize; i++)
            {
                var otk = GenerateX25519KeyPair();
                await _secureStorage.SetAsync($"signal.otpk_{i}_priv", Convert.ToBase64String(otk.PrivateKey));
                oneTimePreKeys.Add(new OneTimePreKeyPublic { KeyId = i, PublicKey = otk.PublicKey });
            }

            return new KeyMaterial
            {
                RegistrationId = GenerateRegistrationId(),
                IdentityPublicKey = idKeyPair.PublicKey,
                SignedPreKeyId = spkId,
                SignedPreKeyPublic = spkPair.PublicKey,
                SignedPreKeySignature = spkSig,
                OneTimePreKeys = oneTimePreKeys,
            };
        }

        // ============================================================
        // X3DH Session Initiation (Sender side — first message to new contact)
        // ============================================================

        /// <summary>
        /// Performs X3DH key agreement with recipient's pre-key bundle.
        /// Returns the initialized Double Ratchet session.
        /// </summary>
        public async Task<DoubleRatchetSession> InitiateX3DHSessionAsync(
            string peerId, PreKeyBundle bundle)
        {
            // Verify SPK signature
            var identityPubForVerify = bundle.IdentityKey;
            if (!Ed25519Verify(identityPubForVerify, bundle.SignedPreKey, bundle.SignedPreKeySignature))
                throw new CryptographicException("SPK signature verification failed for peer " + peerId);

            // Load own identity private key
            var myIdPrivB64 = await _secureStorage.GetAsync(Constants.IdentityPrivateKeyKey)
                ?? throw new InvalidOperationException("Identity key not found");
            var myIdPriv = Convert.FromBase64String(myIdPrivB64);
            var myIdPub = X25519DerivePublic(myIdPriv);

            // Generate ephemeral key pair
            var ekPair = GenerateX25519KeyPair();

            // X3DH DH operations
            // DH1 = X25519(IKa_priv, SPKb)
            var dh1 = X25519Agreement(myIdPriv, bundle.SignedPreKey);
            // DH2 = X25519(EKa_priv, IKb)
            var dh2 = X25519Agreement(ekPair.PrivateKey, bundle.IdentityKey);
            // DH3 = X25519(EKa_priv, SPKb)
            var dh3 = X25519Agreement(ekPair.PrivateKey, bundle.SignedPreKey);

            byte[] masterSecret;
            int? opkId = null;
            if (bundle.OneTimePreKey != null)
            {
                // DH4 = X25519(EKa_priv, OPKb)
                var dh4 = X25519Agreement(ekPair.PrivateKey, bundle.OneTimePreKey);
                var concat = ConcatBytes(dh1, dh2, dh3, dh4);
                masterSecret = HkdfSha256(concat, new byte[32], Encoding.UTF8.GetBytes("LinkUp X3DH v1"), 64);
                opkId = bundle.OneTimePreKeyId;
            }
            else
            {
                var concat = ConcatBytes(dh1, dh2, dh3);
                masterSecret = HkdfSha256(concat, new byte[32], Encoding.UTF8.GetBytes("LinkUp X3DH v1"), 64);
            }

            // Initial DH ratchet step (per Signal Double Ratchet spec):
            // sender does DH(ownRatchetPriv, recipientSPK) before first send
            var ratchetPair = GenerateX25519KeyPair();
            var dhRatchet = X25519Agreement(ratchetPair.PrivateKey, bundle.SignedPreKey);
            var ratchetKdf = HkdfSha256(dhRatchet, masterSecret[..32],
                Encoding.UTF8.GetBytes("LinkUp Ratchet"), 64);
            var rootKey = ratchetKdf[..32];
            var sendChainKey = ratchetKdf[32..];

            var session = new DoubleRatchetSession
            {
                PeerId = peerId,
                RootKey = rootKey,
                SendChainKey = sendChainKey,
                RecvChainKey = new byte[32], // established on first incoming DH ratchet step
                RatchetPrivKey = ratchetPair.PrivateKey,
                RatchetPubKey = ratchetPair.PublicKey,
                PeerRatchetPubKey = bundle.SignedPreKey, // seed: recipient SPK
                InitiatorEphemeralPub = ekPair.PublicKey,
                IsInitiator = true,
                OneTimePreKeyId = opkId ?? -1,
                MessageIndex = 0,
                RecvMessageIndex = 0,
            };

            _sessionCache[peerId] = session;
            await PersistSessionAsync(peerId, session);
            return session;
        }

        // ============================================================
        // Double Ratchet Encryption
        // ============================================================

        /// <summary>
        /// Encrypts a plaintext message using the Double Ratchet for the given peer.
        /// On the very first message (IsInitiator, MessageIndex==0 before this call),
        /// prepends a 69-byte X3DH header so the recipient can establish their session.
        /// Envelope flag: 0x01 = X3DH init | 0x00 = regular ratchet message.
        /// </summary>
        public async Task<byte[]> RatchetEncryptAsync(string peerId, string plaintext)
        {
            var session = await LoadSessionAsync(peerId)
                ?? throw new InvalidOperationException($"No session for peer {peerId}. Call InitiateX3DHSessionAsync first.");

            bool isFirstMessage = session.IsInitiator && session.MessageIndex == 0;
            var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
            var envelope = DoubleRatchetEncrypt(session, plaintextBytes); // increments MessageIndex

            byte[] result;
            if (isFirstMessage)
            {
                // Prepend X3DH header: [0x01] | identityPub(32) | ephemeralPub(32) | opkId(4)
                var idPrivB64 = await _secureStorage.GetAsync(Constants.IdentityPrivateKeyKey)
                    ?? throw new InvalidOperationException("Identity key not found");
                var idPub = X25519DerivePublic(Convert.FromBase64String(idPrivB64));
                var header = ConcatBytes(
                    new byte[] { 0x01 },
                    idPub,
                    session.InitiatorEphemeralPub ?? new byte[32],
                    BitConverter.GetBytes(session.OneTimePreKeyId)
                );
                result = ConcatBytes(header, envelope);
            }
            else
            {
                result = ConcatBytes(new byte[] { 0x00 }, envelope);
            }

            await PersistSessionAsync(peerId, session);
            return result;
        }

        /// <summary>
        /// Returns true if a Double Ratchet session exists for the given peer.
        /// </summary>
        public async Task<bool> HasSessionAsync(string peerId)
        {
            if (_sessionCache.ContainsKey(peerId)) return true;
            var db = await _db.GetConnectionAsync();
            return await db.Table<SignalSessionRecord>().Where(r => r.PeerId == peerId).CountAsync() > 0;
        }

        /// <summary>
        /// Establishes receiver-side session from X3DH parameters sent in the first message.
        /// Call this before RatchetDecryptAsync when the incoming message flag is 0x01.
        /// </summary>
        public async Task AcceptX3DHSessionAsync(
            string senderId, byte[] senderIdentityKey, byte[] senderEphemeralKey, int opkId)
        {
            var spkPrivB64 = await _secureStorage.GetAsync(Constants.SignedPreKeyPrivateKeyKey)
                ?? throw new InvalidOperationException("Signed pre-key not found");
            var spkPriv = Convert.FromBase64String(spkPrivB64);
            var spkPub = X25519DerivePublic(spkPriv);

            var myIdPrivB64 = await _secureStorage.GetAsync(Constants.IdentityPrivateKeyKey)
                ?? throw new InvalidOperationException("Identity key not found");
            var myIdPriv = Convert.FromBase64String(myIdPrivB64);

            // DH1 = X25519(SPKb, IKa)  DH2 = X25519(IKb, EKa)  DH3 = X25519(SPKb, EKa)
            var dh1 = X25519Agreement(spkPriv, senderIdentityKey);
            var dh2 = X25519Agreement(myIdPriv, senderEphemeralKey);
            var dh3 = X25519Agreement(spkPriv, senderEphemeralKey);

            byte[] masterSecret;
            if (opkId >= 0)
            {
                var opkPrivB64 = await _secureStorage.GetAsync($"signal.otpk_{opkId}_priv");
                if (!string.IsNullOrEmpty(opkPrivB64))
                {
                    var dh4 = X25519Agreement(Convert.FromBase64String(opkPrivB64), senderEphemeralKey);
                    masterSecret = HkdfSha256(ConcatBytes(dh1, dh2, dh3, dh4), new byte[32],
                        Encoding.UTF8.GetBytes("LinkUp X3DH v1"), 64);
                    // OPK is one-time — delete after use
                    await _secureStorage.SetAsync($"signal.otpk_{opkId}_priv", "");
                }
                else
                {
                    masterSecret = HkdfSha256(ConcatBytes(dh1, dh2, dh3), new byte[32],
                        Encoding.UTF8.GetBytes("LinkUp X3DH v1"), 64);
                }
            }
            else
            {
                masterSecret = HkdfSha256(ConcatBytes(dh1, dh2, dh3), new byte[32],
                    Encoding.UTF8.GetBytes("LinkUp X3DH v1"), 64);
            }

            // Receiver session: rootKey = masterSecret[0..32].
            // RecvChainKey derived on first DH ratchet step (when we see sender's ratchetPub).
            // RatchetPrivKey = SPK priv (used for that first DH step).
            var session = new DoubleRatchetSession
            {
                PeerId = senderId,
                RootKey = masterSecret[..32],
                SendChainKey = new byte[32],
                RecvChainKey = new byte[32],
                RatchetPrivKey = spkPriv,
                RatchetPubKey = spkPub,
                PeerRatchetPubKey = new byte[32], // zero → triggers DH ratchet on first recv
                IsInitiator = false,
                OneTimePreKeyId = -1,
                MessageIndex = 0,
                RecvMessageIndex = 0,
            };

            _sessionCache[senderId] = session;
            await PersistSessionAsync(senderId, session);
        }

        /// <summary>
        /// Generates additional one-time pre-keys for replenishment.
        /// </summary>
        public async Task<List<OneTimePreKeyPublic>> GenerateOneTimePreKeysAsync(int count)
        {
            var lastIdStr = await _secureStorage.GetAsync("signal.otpk_last_id") ?? "100";
            int lastId = int.Parse(lastIdStr);
            var result = new List<OneTimePreKeyPublic>();
            for (int i = 1; i <= count; i++)
            {
                int keyId = lastId + i;
                var otk = GenerateX25519KeyPair();
                await _secureStorage.SetAsync($"signal.otpk_{keyId}_priv", Convert.ToBase64String(otk.PrivateKey));
                result.Add(new OneTimePreKeyPublic { KeyId = keyId, PublicKey = otk.PublicKey });
            }
            await _secureStorage.SetAsync("signal.otpk_last_id", (lastId + count).ToString());
            return result;
        }

        /// <summary>
        /// Decrypts a ciphertext using the Double Ratchet for the given peer.
        /// Expects the raw ratchet envelope (flag byte already stripped by caller).
        /// </summary>
        public async Task<string> RatchetDecryptAsync(string peerId, byte[] envelope)
        {
            var session = await LoadSessionAsync(peerId)
                ?? throw new InvalidOperationException($"No session for peer {peerId}");

            // Parse envelope: ratchetPub(32) | iv(12) | ciphertext | mac(32)
            if (envelope.Length < 32 + 12 + 32)
                throw new CryptographicException("Invalid envelope length");

            var senderRatchetPub = envelope[..32];
            var iv = envelope[32..44];
            var macBytes = envelope[^32..];
            var ciphertextBytes = envelope[44..^32];

            // Check if DH ratchet step needed
            if (!senderRatchetPub.SequenceEqual(session.PeerRatchetPubKey))
                PerformDHRatchetReceive(session, senderRatchetPub);

            // Derive message key from recv chain
            var messageKey = HmacSha256(session.RecvChainKey, [0x01]);
            session.RecvChainKey = HmacSha256(session.RecvChainKey, [0x02]);
            session.RecvMessageIndex++;

            // Verify MAC
            var macKey = messageKey[..32]; // use same key for both encrypt and MAC
            var computedMac = HmacSha256(macKey, ConcatBytes(iv, ciphertextBytes));
            if (!CryptographicOperations.FixedTimeEquals(computedMac, macBytes))
                throw new CryptographicException("MAC verification failed — message tampered or wrong session");

            // Decrypt AES-256-CBC
            var plaintext = AesCbcDecrypt(messageKey[..32], iv, ciphertextBytes);

            await PersistSessionAsync(peerId, session);
            return Encoding.UTF8.GetString(plaintext);
        }

        private byte[] DoubleRatchetEncrypt(DoubleRatchetSession session, byte[] plaintext)
        {
            // Derive message key from send chain
            var messageKey = HmacSha256(session.SendChainKey, [0x01]);
            session.SendChainKey = HmacSha256(session.SendChainKey, [0x02]);
            session.MessageIndex++;

            var iv = new byte[12];
            _rng.NextBytes(iv);

            // AES-256-CBC encrypt
            var ciphertext = AesCbcEncrypt(messageKey[..32], iv, plaintext);

            // MAC
            var mac = HmacSha256(messageKey[..32], ConcatBytes(iv, ciphertext));

            // Envelope: ratchetPub(32) | iv(12) | ciphertext | mac(32)
            return ConcatBytes(session.RatchetPubKey, iv, ciphertext, mac);
        }

        private void PerformDHRatchetReceive(DoubleRatchetSession session, byte[] newPeerRatchetPub)
        {
            // DH with our current ratchet private key and new peer ratchet pub
            var dhResult = X25519Agreement(session.RatchetPrivKey, newPeerRatchetPub);
            var kdfOut = HkdfSha256(dhResult, session.RootKey, Encoding.UTF8.GetBytes("LinkUp Ratchet"), 64);
            session.RootKey = kdfOut[..32];
            session.RecvChainKey = kdfOut[32..];
            session.PeerRatchetPubKey = newPeerRatchetPub;

            // Generate new send ratchet key pair
            var newRatchet = GenerateX25519KeyPair();
            var dhResult2 = X25519Agreement(newRatchet.PrivateKey, newPeerRatchetPub);
            var kdfOut2 = HkdfSha256(dhResult2, session.RootKey, Encoding.UTF8.GetBytes("LinkUp Ratchet"), 64);
            session.RootKey = kdfOut2[..32];
            session.SendChainKey = kdfOut2[32..];
            session.RatchetPrivKey = newRatchet.PrivateKey;
            session.RatchetPubKey = newRatchet.PublicKey;
        }

        // ============================================================
        // Sender Keys (Group E2EE)
        // ============================================================

        /// <summary>
        /// Creates a new Sender Key session for a group.
        /// The SenderKeyDistributionMessage must be encrypted pairwise and sent to each member.
        /// </summary>
        public SenderKeySession CreateSenderKey(string groupId)
        {
            var senderKeySecret = new byte[32];
            _rng.NextBytes(senderKeySecret);
            var chainKey = HkdfSha256(senderKeySecret, Encoding.UTF8.GetBytes(groupId), Encoding.UTF8.GetBytes("LinkUp SenderKey"), 32);

            var session = new SenderKeySession
            {
                GroupId = groupId,
                SenderKeySecret = senderKeySecret,
                ChainKey = chainKey,
                MessageIndex = 0,
            };
            _senderKeyCache[groupId] = session;
            return session;
        }

        /// <summary>
        /// Encrypts a group message using Sender Keys.
        /// Returns single ciphertext — server fans out to all members.
        /// </summary>
        public byte[] EncryptGroupMessage(string groupId, string plaintext)
        {
            if (!_senderKeyCache.TryGetValue(groupId, out var session))
                throw new InvalidOperationException($"No sender key session for group {groupId}");

            var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
            var messageKey = HmacSha256(session.ChainKey, [0x01]);
            session.ChainKey = HmacSha256(session.ChainKey, [0x02]);
            session.MessageIndex++;

            var iv = new byte[12];
            _rng.NextBytes(iv);

            var ciphertext = AesCbcEncrypt(messageKey[..32], iv, plaintextBytes);
            var mac = HmacSha256(messageKey[..32], ConcatBytes(iv, ciphertext));

            // Group envelope: messageIndex(4) | iv(12) | ciphertext | mac(32)
            var indexBytes = BitConverter.GetBytes(session.MessageIndex);
            return ConcatBytes(indexBytes, iv, ciphertext, mac);
        }

        /// <summary>
        /// Decrypts a group message using the stored Sender Key for that group+sender.
        /// </summary>
        public string DecryptGroupMessage(string groupId, byte[] envelope)
        {
            if (!_senderKeyCache.TryGetValue(groupId, out var session))
                throw new InvalidOperationException($"No sender key session for group {groupId}");

            if (envelope.Length < 4 + 12 + 32)
                throw new CryptographicException("Invalid group envelope");

            var iv = envelope[4..16];
            var macBytes = envelope[^32..];
            var ciphertextBytes = envelope[16..^32];

            var messageKey = HmacSha256(session.ChainKey, [0x01]);
            session.ChainKey = HmacSha256(session.ChainKey, [0x02]);
            session.MessageIndex++;

            var computedMac = HmacSha256(messageKey[..32], ConcatBytes(iv, ciphertextBytes));
            if (!CryptographicOperations.FixedTimeEquals(computedMac, macBytes))
                throw new CryptographicException("Group MAC verification failed");

            var plaintext = AesCbcDecrypt(messageKey[..32], iv, ciphertextBytes);
            return Encoding.UTF8.GetString(plaintext);
        }

        // ============================================================
        // Safety Number
        // ============================================================

        public async Task<string> ComputeSafetyNumberAsync(
            string localPhone, string remotePhone, byte[] remoteIdentityKey)
        {
            var localIdPrivB64 = await _secureStorage.GetAsync(Constants.IdentityPrivateKeyKey)
                ?? throw new InvalidOperationException("No identity key");
            var localPrivKey = Convert.FromBase64String(localIdPrivB64);
            var localPubKey = X25519DerivePublic(localPrivKey);

            // Signal safety number: fingerprints of both sides sorted
            var localFp = ComputeFingerprint(localPubKey, Encoding.UTF8.GetBytes(localPhone));
            var remoteFp = ComputeFingerprint(remoteIdentityKey, Encoding.UTF8.GetBytes(remotePhone));

            var combined = ConcatBytes(localFp, remoteFp);
            var mac = HmacSha256(localPubKey, combined);
            return FormatSafetyNumber(mac);
        }

        private static byte[] ComputeFingerprint(byte[] key, byte[] identifier)
        {
            // 5200 iterations of SHA-512 as per Signal spec
            var combined = ConcatBytes(key, identifier);
            var hash = combined;
            for (int i = 0; i < 5200; i++)
                hash = SHA512.HashData(ConcatBytes(hash, combined));
            return hash[..30];
        }

        // ============================================================
        // Session persistence
        // ============================================================

        private async Task PersistSessionAsync(string peerId, DoubleRatchetSession session)
        {
            try
            {
                var db = await _db.GetConnectionAsync();
                var data = SerializeSession(session);
                var existing = await db.Table<SignalSessionRecord>()
                    .Where(r => r.PeerId == peerId)
                    .FirstOrDefaultAsync();

                if (existing == null)
                    await db.InsertAsync(new SignalSessionRecord { Id = peerId, PeerId = peerId, SessionData = data });
                else
                {
                    existing.SessionData = data;
                    await db.UpdateAsync(existing);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Signal] PersistSession error: {ex.Message}");
            }
        }

        private async Task<DoubleRatchetSession?> LoadSessionAsync(string peerId)
        {
            if (_sessionCache.TryGetValue(peerId, out var cached))
                return cached;

            var db = await _db.GetConnectionAsync();
            var record = await db.Table<SignalSessionRecord>()
                .Where(r => r.PeerId == peerId)
                .FirstOrDefaultAsync();

            if (record?.SessionData == null) return null;

            var session = DeserializeSession(record.SessionData);
            _sessionCache[peerId] = session;
            return session;
        }

        private static byte[] SerializeSession(DoubleRatchetSession s)
        {
            // Format (v2, 237 bytes):
            // rootKey(32) | sendChain(32) | recvChain(32) | ratchetPriv(32) | ratchetPub(32)
            // | peerRatchetPub(32) | msgIdx(4) | recvMsgIdx(4) | ephPub(32) | isInitiator(1) | opkId(4)
            var buf = new byte[237];
            int off = 0;
            Buffer.BlockCopy(s.RootKey, 0, buf, off, 32); off += 32;
            Buffer.BlockCopy(s.SendChainKey, 0, buf, off, 32); off += 32;
            Buffer.BlockCopy(s.RecvChainKey, 0, buf, off, 32); off += 32;
            Buffer.BlockCopy(s.RatchetPrivKey, 0, buf, off, 32); off += 32;
            Buffer.BlockCopy(s.RatchetPubKey, 0, buf, off, 32); off += 32;
            var peerPub = s.PeerRatchetPubKey ?? new byte[32];
            Buffer.BlockCopy(peerPub, 0, buf, off, 32); off += 32;
            Buffer.BlockCopy(BitConverter.GetBytes(s.MessageIndex), 0, buf, off, 4); off += 4;
            Buffer.BlockCopy(BitConverter.GetBytes(s.RecvMessageIndex), 0, buf, off, 4); off += 4;
            var ephPub = s.InitiatorEphemeralPub ?? new byte[32];
            Buffer.BlockCopy(ephPub, 0, buf, off, 32); off += 32;
            buf[off] = s.IsInitiator ? (byte)1 : (byte)0; off += 1;
            Buffer.BlockCopy(BitConverter.GetBytes(s.OneTimePreKeyId), 0, buf, off, 4);
            return buf;
        }

        private static DoubleRatchetSession DeserializeSession(byte[] data)
        {
            int off = 0;
            var s = new DoubleRatchetSession();
            s.RootKey = data[off..(off + 32)]; off += 32;
            s.SendChainKey = data[off..(off + 32)]; off += 32;
            s.RecvChainKey = data[off..(off + 32)]; off += 32;
            s.RatchetPrivKey = data[off..(off + 32)]; off += 32;
            s.RatchetPubKey = data[off..(off + 32)]; off += 32;
            s.PeerRatchetPubKey = data[off..(off + 32)]; off += 32;
            s.MessageIndex = BitConverter.ToInt32(data, off); off += 4;
            s.RecvMessageIndex = BitConverter.ToInt32(data, off); off += 4;
            if (data.Length >= 237)
            {
                s.InitiatorEphemeralPub = data[off..(off + 32)]; off += 32;
                s.IsInitiator = data[off] == 1; off += 1;
                s.OneTimePreKeyId = BitConverter.ToInt32(data, off);
            }
            return s;
        }

        public void ClearMemoryCaches()
        {
            _sessionCache.Clear();
            _senderKeyCache.Clear();
        }

        // ============================================================
        // BouncyCastle Cryptographic Primitives
        // ============================================================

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
            catch
            {
                return false;
            }
        }

        /// <summary>HKDF-SHA256 key derivation.</summary>
        public static byte[] HkdfSha256(byte[] ikm, byte[] salt, byte[] info, int outputLen)
        {
            var hkdf = new HkdfBytesGenerator(new Sha256Digest());
            hkdf.Init(new HkdfParameters(ikm, salt, info));
            var output = new byte[outputLen];
            hkdf.GenerateBytes(output, 0, outputLen);
            return output;
        }

        /// <summary>HMAC-SHA256.</summary>
        public static byte[] HmacSha256(byte[] key, byte[] data)
        {
            var hmac = new HMac(new Sha256Digest());
            hmac.Init(new KeyParameter(key));
            hmac.BlockUpdate(data, 0, data.Length);
            var result = new byte[32];
            hmac.DoFinal(result, 0);
            return result;
        }

        /// <summary>AES-256-CBC encryption with PKCS7 padding.</summary>
        public static byte[] AesCbcEncrypt(byte[] key, byte[] iv, byte[] plaintext)
        {
            var cipher = new PaddedBufferedBlockCipher(new CbcBlockCipher(new AesEngine()), new Pkcs7Padding());
            cipher.Init(true, new ParametersWithIV(new KeyParameter(key), iv));
            var output = new byte[cipher.GetOutputSize(plaintext.Length)];
            int len = cipher.ProcessBytes(plaintext, 0, plaintext.Length, output, 0);
            cipher.DoFinal(output, len);
            return output;
        }

        /// <summary>AES-256-CBC decryption with PKCS7 padding.</summary>
        public static byte[] AesCbcDecrypt(byte[] key, byte[] iv, byte[] ciphertext)
        {
            var cipher = new PaddedBufferedBlockCipher(new CbcBlockCipher(new AesEngine()), new Pkcs7Padding());
            cipher.Init(false, new ParametersWithIV(new KeyParameter(key), iv));
            var output = new byte[cipher.GetOutputSize(ciphertext.Length)];
            int len = cipher.ProcessBytes(ciphertext, 0, ciphertext.Length, output, 0);
            int finalLen = cipher.DoFinal(output, len);
            return output[..(len + finalLen)];
        }

        // ============================================================
        // Helpers
        // ============================================================

        private static int GenerateRegistrationId()
        {
            var bytes = new byte[4];
            RandomNumberGenerator.Fill(bytes);
            return Math.Abs(BitConverter.ToInt32(bytes, 0)) % 16380 + 1;
        }

        public static byte[] ConcatBytes(params byte[][] arrays)
        {
            var totalLen = arrays.Sum(a => a.Length);
            var result = new byte[totalLen];
            int offset = 0;
            foreach (var arr in arrays)
            {
                Buffer.BlockCopy(arr, 0, result, offset, arr.Length);
                offset += arr.Length;
            }
            return result;
        }

        private static string FormatSafetyNumber(byte[] mac)
        {
            var digits = string.Concat(mac.Select(b => b.ToString("D3")));
            var truncated = digits[..60];
            return string.Join(" ", Enumerable.Range(0, 12).Select(i => truncated.Substring(i * 5, 5)));
        }
    }

    // ============================================================
    // Supporting data types
    // ============================================================

    public class KeyPairBytes
    {
        public byte[] PrivateKey { get; }
        public byte[] PublicKey { get; }
        public KeyPairBytes(byte[] priv, byte[] pub) { PrivateKey = priv; PublicKey = pub; }
    }

    public class DoubleRatchetSession
    {
        public string PeerId { get; set; } = "";
        public byte[] RootKey { get; set; } = new byte[32];
        public byte[] SendChainKey { get; set; } = new byte[32];
        public byte[] RecvChainKey { get; set; } = new byte[32];
        public byte[] RatchetPrivKey { get; set; } = new byte[32];
        public byte[] RatchetPubKey { get; set; } = new byte[32];
        public byte[]? PeerRatchetPubKey { get; set; }
        public byte[]? InitiatorEphemeralPub { get; set; }
        public bool IsInitiator { get; set; }
        public int MessageIndex { get; set; }
        public int RecvMessageIndex { get; set; }
        /// <summary>OPK id used in X3DH (-1 if none). Needed to reconstruct X3DH header on first send.</summary>
        public int OneTimePreKeyId { get; set; } = -1;
    }

    public class SenderKeySession
    {
        public string GroupId { get; set; } = "";
        public byte[] SenderKeySecret { get; set; } = new byte[32];
        public byte[] ChainKey { get; set; } = new byte[32];
        public int MessageIndex { get; set; }
    }

    public class PreKeyBundle
    {
        public string UserId { get; set; } = "";
        public string DeviceId { get; set; } = "";
        public byte[] IdentityKey { get; set; } = Array.Empty<byte>();
        public byte[] SignedPreKey { get; set; } = Array.Empty<byte>();
        public byte[] SignedPreKeySignature { get; set; } = Array.Empty<byte>();
        public byte[]? OneTimePreKey { get; set; }
        public int? OneTimePreKeyId { get; set; }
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
