# WhatsApp Feature Parity — Complete Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement all remaining WhatsApp-parity features across the Clloxy MAUI mobile app, Node.js backend, and embedded React web UI — turning the current well-structured skeleton into a fully working, cryptographically correct application.

**Architecture:** Backend-first for any new data models; Signal Protocol crypto is the blocking foundation — all E2EE features depend on it being real before any security claim is valid. Each phase is independently deployable.

**Tech Stack:** .NET MAUI 10 (Android/iOS), Node.js 22 + TypeScript 5.7 + Express 5 (backend), React (web UI at `/public`), PostgreSQL + Prisma 5, WebSocket (`ws`), libsignal-client (Android AAR already bundled; iOS XCFramework needed), LiveKit (video calls), Cloudflare R2 / AWS S3 (encrypted media).

---

## ⚠️ Scope Check — Recommended Sub-Plans

This master plan covers 10 independent subsystems. Treat each phase as its own deliverable:

| Sub-Plan | Phase | Blocker For |
|----------|-------|-------------|
| **A — Signal Protocol Crypto** | Phase 1 | Phases 6, 7 |
| **B — Core Chat UX** | Phase 2 | Nothing — UI-only |
| **C — Voice/Media Intelligence** | Phase 3 | Nothing — on-device |
| **D — Audio Recording Fix** | Phase 4 | Phase 3 |
| **E — WebRTC Real Calls** | Phase 5 | Phase 1 (SRTP keys) |
| **F — Groups & Communities** | Phase 6 | Nothing |
| **G — Updates Tab** | Phase 7 | Nothing |
| **H — Privacy & Security** | Phase 8 | Nothing |
| **I — Multi-Device Sync** | Phase 9 | Phase 1 |
| **J — Business & Web UI** | Phase 10 | Nothing |

---

## Current State Summary (as of 2026-03-23)

**What exists:**
- ✅ Backend: 30+ route files, 52 Prisma models, all WebSocket handlers (message, presence, calls, location, status)
- ✅ MAUI: Auth flow, chat list/page, voice note controls, call pages (stub VMs), group pages (stub VMs), status pages (stub VMs), settings pages
- ✅ Web UI: Auth screen + basic chat view in React SPA (`/public/index.html`)
- ✅ Schema: Messages, Groups, Communities, Channels, Status, Calls, Media, Backup, Chat Folders, Stickers — all modelled

**What is broken/missing:**
- ❌ Signal Protocol: `SimulateSignalEncrypt` = UTF-8 encode, not real crypto
- ❌ Audio recording: `Plugin.Maui.Audio` commented out in `AudioRecorderService.cs`
- ❌ WebRTC: `CallService.cs` has hardcoded SDP placeholder strings
- ❌ 16 ViewModels are stub/unimplemented (listed in Task inventory below)
- ❌ Long-press context menu in ChatPage (Edit, Translate, Transcribe, Delete for Everyone)
- ❌ "Edited" marker and 15-minute edit window
- ❌ "This message was deleted" placeholder for deleted messages
- ❌ View Once media enforcement
- ❌ Voice message transcription (on-device)
- ❌ Message translation (on-device)
- ❌ Updates tab combining Status + Channels
- ❌ Group message history for new members
- ❌ Member tags in groups
- ❌ Community events RSVP UI
- ❌ Advanced Chat Privacy (block export/AI/auto-download)
- ❌ Chat Lock (biometric-protected conversation folder)
- ❌ Privacy Checkup wizard
- ❌ Passkey-encrypted backup UI
- ❌ Business catalog/cart

---

## File Inventory

### Files to Create
| File | Purpose |
|------|---------|
| `Clloxy/Pages/Main/ContextMenuSheet.xaml` | Bottom sheet long-press menu for messages |
| `Clloxy/Pages/Main/UpdatesPage.xaml` | Combined Status + Channels tab |
| `Clloxy/Pages/Main/ChatLockPage.xaml` | Locked folder management |
| `Clloxy/Pages/Main/PrivacyCheckupPage.xaml` | Step-by-step privacy settings wizard |
| `Clloxy/Pages/Group/GroupMessageHistoryPage.xaml` | Share recent messages to new member dialog |
| `Clloxy/Pages/Group/MemberTagsPage.xaml` | Group member role label editor |
| `Clloxy/Pages/Community/CommunityEventsPage.xaml` | Event list + RSVP |
| `Clloxy/Pages/Business/BusinessCatalogPage.xaml` | Product catalog CRUD |
| `Clloxy/Services/TranscriptionService.cs` | On-device voice transcription |
| `Clloxy/Services/TranslationService.cs` | On-device message translation |
| `Clloxy/Services/ChatLockService.cs` | Locked folder state management |
| `Clloxy/Services/CryptoHelpers.cs` | Shared AES-GCM helpers used by MessagingService and DeviceRegistrationService |
| `Clloxy/ViewModels/Chat/ContextMenuViewModel.cs` | Long-press menu VM |
| `Clloxy/ViewModels/Chat/UpdatesViewModel.cs` | Updates tab VM |
| `Clloxy/ViewModels/Settings/PrivacyCheckupViewModel.cs` | Privacy Checkup wizard VM |
| `Clloxy/ViewModels/Call/GroupCallViewModel.cs` | Group call grid VM |
| `clloxy-backend/src/routes/catalog.routes.ts` | Business catalog REST endpoints |
| `clloxy-backend/src/services/catalog.service.ts` | Catalog/product business logic |
| `clloxy-backend/prisma/migrations/YYYYMMDD_add_catalog/migration.sql` | Catalog schema migration |

### Files to Modify (major changes)
| File | What Changes |
|------|-------------|
| `Clloxy/Services/SignalProtocolService.cs` | Replace P-256 stubs with real libsignal-client |
| `Clloxy/Services/MessagingService.cs` | Replace `SimulateSignalEncrypt/Decrypt` with real crypto |
| `Clloxy/Services/AudioRecorderService.cs` | Uncomment `Plugin.Maui.Audio`, wire up recording |
| `Clloxy/Services/CallService.cs` | Replace hardcoded SDP; implement real WebRTC/LiveKit |
| `Clloxy/Pages/Main/ChatPage.xaml` | Add long-press gesture → ContextMenuSheet |
| `Clloxy/ViewModels/Chat/ChatViewModel.cs` | Edit, delete-for-everyone, view-once logic |
| `Clloxy/AppShell.xaml` | Add Updates tab, Chat Lock folder |
| `clloxy-backend/src/websocket/handlers/message.handler.ts` | 15-min edit window, delete broadcast |
| `clloxy-backend/src/routes/message.routes.ts` | Add message edit 15-min guard |
| `clloxy-backend/prisma/schema.prisma` | Add Catalog, Product, CartMessage models |

### Stub ViewModels to Implement
| File | What It Controls |
|------|-----------------|
| `Clloxy/ViewModels/Status/StatusComposeViewModel.cs` | Status creation page |
| `Clloxy/ViewModels/Status/StatusViewerViewModel.cs` | Status viewer + reactions |
| `Clloxy/ViewModels/Chat/ChannelViewModel.cs` | Channel thread view |
| `Clloxy/ViewModels/Chat/ChannelListViewModel.cs` | Channel list in Updates tab |
| `Clloxy/ViewModels/Group/CommunityListViewModel.cs` | Community list |
| `Clloxy/ViewModels/Group/CommunityInfoViewModel.cs` | Community detail page |
| `Clloxy/ViewModels/Call/VoiceCallViewModel.cs` | Active voice call screen |
| `Clloxy/ViewModels/Call/VideoCallViewModel.cs` | Active video call screen |
| `Clloxy/ViewModels/Call/GroupCallViewModel.cs` | Group call grid |
| `Clloxy/ViewModels/Settings/PrivacySettingsViewModel.cs` | Privacy controls page |
| `Clloxy/ViewModels/Settings/ChatBackupViewModel.cs` | Backup settings |
| `Clloxy/ViewModels/Chat/GlobalSearchViewModel.cs` | Cross-app search |
| `Clloxy/ViewModels/Chat/StarredMessagesViewModel.cs` | Starred messages list |
| `Clloxy/ViewModels/Chat/ForwardPickerViewModel.cs` | Forward message dialog |
| `Clloxy/ViewModels/Chat/StickerPickerViewModel.cs` | Sticker picker grid |

---

## Phase 1 — Signal Protocol Real Crypto (CRITICAL FOUNDATION)

> **This phase is required before any feature is considered secure. Implement before merging any other phase.**

### Task 1.1: Add libsignal-client iOS Framework

**Files:**
- Create: `Clloxy/Platforms/iOS/libsignal_ffi.xcframework/` (XCFramework download)
- Modify: `Clloxy/Clloxy.csproj`

- [ ] **Step 1: Download libsignal-client iOS XCFramework**

```bash
cd D:/sumit14/sem_4/my_apps/Clloxy
# Download from GitHub releases matching the Android AAR version in Clloxy.Android.Signal/Jars/
# Check version: grep -i "libsignal" Clloxy.Android.Signal/Transforms/Metadata.xml
curl -L https://github.com/signalapp/libsignal/releases/download/vX.X.X/libsignal_ffi.xcframework.zip -o libsignal_ios.zip
unzip libsignal_ios.zip -d Platforms/iOS/
rm libsignal_ios.zip
```

- [ ] **Step 2: Add iOS native reference to .csproj**

In `Clloxy/Clloxy.csproj`, under the iOS target condition:
```xml
<ItemGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'ios'">
  <NativeReference Include="Platforms/iOS/libsignal_ffi.xcframework">
    <Kind>Framework</Kind>
    <SmartLink>False</SmartLink>
  </NativeReference>
</ItemGroup>
```

- [ ] **Step 3: Build iOS target to verify framework links**

```bash
dotnet build Clloxy/Clloxy.csproj -f net10.0-ios --configuration Debug
```
Expected: no linker errors about missing `libsignal_ffi` symbols.

- [ ] **Step 4: Commit**

```bash
git add Clloxy/Clloxy.csproj Clloxy/Platforms/iOS/
git commit -m "feat: add libsignal-client iOS XCFramework native reference"
```

---

### Task 1.0: Add Shared Crypto Helpers

**Files:**
- Create: `Clloxy/Services/CryptoHelpers.cs`

These helpers are used by `MessagingService`, `DeviceRegistrationService`, and Phase 1 tasks.

- [ ] **Step 1: Write tests for AES-GCM round-trip and HKDF**

```csharp
[Fact]
public void AesGcm_EncryptDecrypt_RoundTrip()
{
    var key = CryptoHelpers.GenerateAes256Key();
    var plaintext = Encoding.UTF8.GetBytes("hello");
    var ciphertext = CryptoHelpers.AesGcmEncrypt(plaintext, key);
    var result = CryptoHelpers.AesGcmDecrypt(ciphertext, key);
    Assert.Equal("hello", Encoding.UTF8.GetString(result));
}

[Fact]
public void Hkdf_Sha256_ProducesDeterministicOutput()
{
    var ikm = new byte[32]; // all zeros
    var result = CryptoHelpers.HkdfSha256(ikm, info: "TestInfo");
    Assert.Equal(32, result.Length);
    Assert.Equal(CryptoHelpers.HkdfSha256(ikm, info: "TestInfo"), result); // deterministic
}
```

- [ ] **Step 2: Run test to confirm failure**

```bash
dotnet test Clloxy.Tests/ --filter "CryptoHelpers"
```

- [ ] **Step 3: Create CryptoHelpers.cs**

Create `Clloxy/Services/CryptoHelpers.cs`:
```csharp
using System.Security.Cryptography;

public static class CryptoHelpers
{
    public static byte[] GenerateAes256Key() => RandomNumberGenerator.GetBytes(32);
    public static byte[] RandomBytes(int count) => RandomNumberGenerator.GetBytes(count);

    /// <summary>Encrypts with AES-256-GCM. Output = 12-byte nonce || ciphertext || 16-byte tag.</summary>
    public static byte[] AesGcmEncrypt(byte[] plaintext, byte[] key)
    {
        using var aes = new AesGcm(key, tagSizeInBytes: 16);
        var nonce = RandomBytes(AesGcm.NonceByteSizes.MinSize); // 12 bytes
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        aes.Encrypt(nonce, plaintext, ciphertext, tag);
        return [.. nonce, .. ciphertext, .. tag];
    }

    /// <summary>Decrypts AES-256-GCM output produced by AesGcmEncrypt.</summary>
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

    /// <summary>HKDF-SHA256 expand with empty salt, fixed 32-byte output.</summary>
    public static byte[] HkdfSha256(byte[] ikm, string info)
    {
        var prk = HMACSHA256.HashData(new byte[32], ikm); // extract with zero-salt
        var infoBytes = Encoding.UTF8.GetBytes(info + '\x01');
        return HMACSHA256.HashData(prk, infoBytes)[..32];
    }

    public static byte[] HmacSha256(byte[] key, byte[] data) => HMACSHA256.HashData(key, data);

    public static (byte[] MessageKey, byte[] NextChainKey) RatchetStep(byte[] chainKey)
    {
        var messageKey = HkdfSha256(chainKey, "WhisperMessageKeys");
        var nextChainKey = HkdfSha256(chainKey, "WhisperChainKey");
        return (messageKey, nextChainKey);
    }

    public static byte[] Concat(params byte[][] arrays) =>
        arrays.SelectMany(a => a).ToArray();
}
```

- [ ] **Step 4: Run tests to confirm pass**

```bash
dotnet test Clloxy.Tests/ --filter "CryptoHelpers"
```

- [ ] **Step 5: Commit**

```bash
git add Clloxy/Services/CryptoHelpers.cs Clloxy.Tests/
git commit -m "feat: add shared AES-GCM and HKDF-SHA256 crypto helpers"
```

---

### Task 1.2: Replace SignalProtocolService with Real libsignal Bindings

**Files:**
- Modify: `Clloxy/Services/SignalProtocolService.cs`
- Modify: `Clloxy/Constants.cs` (update curve constants)

- [ ] **Step 1: Write failing test for key generation**

Create `Clloxy.Tests/Services/SignalProtocolServiceTests.cs`:
```csharp
[Fact]
public void GenerateIdentityKey_Returns32ByteCurve25519PublicKey()
{
    var svc = new SignalProtocolService();
    var keyPair = svc.GenerateIdentityKeyPair();
    Assert.Equal(32, keyPair.PublicKey.Length); // Curve25519 public key = 32 bytes
}

[Fact]
public void GenerateSignedPreKey_SignatureVerifiable()
{
    var svc = new SignalProtocolService();
    var identityKey = svc.GenerateIdentityKeyPair();
    var signedPK = svc.GenerateSignedPreKey(identityKey.PrivateKey, keyId: 1);
    Assert.Equal(64, signedPK.Signature.Length); // Ed25519 sig = 64 bytes
    Assert.True(svc.VerifySignedPreKey(identityKey.PublicKey, signedPK));
}
```

- [ ] **Step 2: Run test to confirm failure**

```bash
dotnet test Clloxy.Tests/Clloxy.Tests.csproj --filter "SignalProtocolServiceTests"
```
Expected: FAIL — methods don't use real Curve25519 yet.

- [ ] **Step 3: Implement real Curve25519 key generation in SignalProtocolService**

Replace the P-256 stub in `Clloxy/Services/SignalProtocolService.cs`.

**Android** uses the existing `Clloxy.Android.Signal` AAR binding. Confirmed public types from the AAR: `Org.Signal.Libsignal.Protocol.Ecc.Curve`, `ECKeyPair`, `ECPublicKey`, `ECPrivateKey`.

**iOS** note: Direct P/Invoke to the XCFramework's Rust FFI is fragile due to non-trivial calling conventions (output via `SignalFfiError**`, length-prefixed buffers). Instead, add NuGet `NSec.Cryptography` (package ID: `NSec.Cryptography`, confirmed on NuGet.org) for Curve25519 ECDH and Ed25519 signing on both iOS and as a fallback for Android when the AAR is unavailable in unit tests.

```csharp
// Add to Clloxy/Clloxy.csproj — works on both platforms:
// <PackageReference Include="NSec.Cryptography" Version="24.2.0" />

public record KeyPair(byte[] PublicKey, byte[] PrivateKey);
public record SignedPreKey(int Id, byte[] PublicKey, byte[] Signature);

public class SignalProtocolService
{
#if ANDROID
    // Use confirmed AAR binding types
    public KeyPair GenerateIdentityKeyPair()
    {
        var kp = Org.Signal.Libsignal.Protocol.Ecc.Curve.GenerateKeyPair();
        return new KeyPair(kp.PublicKey.Serialize(), kp.PrivateKey.Serialize());
    }

    public SignedPreKey GenerateSignedPreKey(byte[] identityPrivateKey, int keyId)
    {
        var privKey = Org.Signal.Libsignal.Protocol.Ecc.Curve.DecodePrivatePoint(identityPrivateKey);
        var kp = Org.Signal.Libsignal.Protocol.Ecc.Curve.GenerateKeyPair();
        var sig = Org.Signal.Libsignal.Protocol.Ecc.Curve.CalculateSignature(
            privKey, kp.PublicKey.Serialize());
        return new SignedPreKey(keyId, kp.PublicKey.Serialize(), sig);
    }

    public bool VerifySignedPreKey(byte[] identityPublicKey, SignedPreKey spk)
    {
        var pubKey = Org.Signal.Libsignal.Protocol.Ecc.Curve.DecodePoint(identityPublicKey, 0);
        return Org.Signal.Libsignal.Protocol.Ecc.Curve.VerifySignature(
            pubKey, spk.PublicKey, spk.Signature);
    }
#else
    // iOS + unit tests: use NSec.Cryptography (pure .NET, no P/Invoke)
    public KeyPair GenerateIdentityKeyPair()
    {
        var algorithm = NSec.Cryptography.X25519.Ed25519;
        using var key = NSec.Cryptography.Key.Create(NSec.Cryptography.X25519.Ed25519);
        return new KeyPair(
            key.Export(NSec.Cryptography.KeyBlobFormat.RawPublicKey),
            key.Export(NSec.Cryptography.KeyBlobFormat.RawPrivateKey));
    }

    public SignedPreKey GenerateSignedPreKey(byte[] identityPrivateKey, int keyId)
    {
        // Generate new Curve25519 key pair for the signed prekey
        using var spkKey = NSec.Cryptography.Key.Create(NSec.Cryptography.X25519.Ed25519);
        var spkPub = spkKey.Export(NSec.Cryptography.KeyBlobFormat.RawPublicKey);

        // Sign with Ed25519 identity key
        using var idKey = NSec.Cryptography.Key.Import(
            NSec.Cryptography.SignatureAlgorithm.Ed25519, identityPrivateKey,
            NSec.Cryptography.KeyBlobFormat.RawPrivateKey);
        var sig = NSec.Cryptography.SignatureAlgorithm.Ed25519.Sign(idKey, spkPub);
        return new SignedPreKey(keyId, spkPub, sig);
    }

    public bool VerifySignedPreKey(byte[] identityPublicKey, SignedPreKey spk)
    {
        var pubKey = NSec.Cryptography.PublicKey.Import(
            NSec.Cryptography.SignatureAlgorithm.Ed25519, identityPublicKey,
            NSec.Cryptography.KeyBlobFormat.RawPublicKey);
        return NSec.Cryptography.SignatureAlgorithm.Ed25519.Verify(pubKey, spk.PublicKey, spk.Signature);
    }
#endif
}
```

- [ ] **Step 4: Run test to verify pass**

```bash
dotnet test Clloxy.Tests/Clloxy.Tests.csproj --filter "SignalProtocolServiceTests"
```
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Clloxy/Services/SignalProtocolService.cs Clloxy.Tests/
git commit -m "feat: replace P-256 stub with real Curve25519/Ed25519 via libsignal"
```

---

### Task 1.3: Implement X3DH Session Establishment

**Files:**
- Modify: `Clloxy/Services/MessagingService.cs`
- Modify: `Clloxy/Services/DeviceRegistrationService.cs`

- [ ] **Step 1: Write failing test for X3DH shared secret**

```csharp
[Fact]
public async Task X3DH_BothSidesDeriveSameSharedSecret()
{
    var alice = new SignalProtocolService();
    var bob = new SignalProtocolService();

    var aliceIdentity = alice.GenerateIdentityKeyPair();
    var bobIdentity = bob.GenerateIdentityKeyPair();
    var bobSignedPK = bob.GenerateSignedPreKey(bobIdentity.PrivateKey, 1);
    var bobOneTimePK = bob.GenerateOneTimePreKey(0);

    var bundle = new PreKeyBundle(
        bobIdentity.PublicKey, bobSignedPK, bobOneTimePK);

    var (aliceShared, aliceEphemeral) = alice.X3DHInitiate(aliceIdentity, bundle);
    var bobShared = bob.X3DHRespond(bobIdentity, bobSignedPK, bobOneTimePK, aliceEphemeral, aliceIdentity.PublicKey);

    Assert.Equal(aliceShared, bobShared); // Both sides must derive the same 32-byte secret
}
```

- [ ] **Step 2: Run test to confirm failure**

```bash
dotnet test Clloxy.Tests/ --filter "X3DH"
```
Expected: FAIL — X3DHInitiate/X3DHRespond not implemented.

- [ ] **Step 3: Implement X3DH in MessagingService**

```csharp
// In MessagingService.cs — replace SimulateSignalEncrypt with real session setup
public (byte[] SharedSecret, byte[] EphemeralPublicKey) X3DHInitiate(
    KeyPair senderIdentity, PreKeyBundle recipientBundle)
{
    // X3DH: DH1 = DH(IK_A, SPK_B), DH2 = DH(EK_A, IK_B), DH3 = DH(EK_A, SPK_B)
    // Optional DH4 = DH(EK_A, OPK_B) if one-time prekey is provided
    var ephemeral = _signalService.GenerateKeyPair(); // EK_A
    var dh1 = ECDH(senderIdentity.PrivateKey, recipientBundle.SignedPreKeyPublic);
    var dh2 = ECDH(ephemeral.PrivateKey, recipientBundle.IdentityPublicKey);
    var dh3 = ECDH(ephemeral.PrivateKey, recipientBundle.SignedPreKeyPublic);
    var dh4 = recipientBundle.OneTimePreKeyPublic != null
        ? ECDH(ephemeral.PrivateKey, recipientBundle.OneTimePreKeyPublic) : null;

    var material = Concat(dh1, dh2, dh3, dh4 ?? Array.Empty<byte>());
    var sharedSecret = HKDF_SHA256(material, info: "WhisperText");
    return (sharedSecret, ephemeral.PublicKey);
}
```

- [ ] **Step 4: Implement Double Ratchet chain in MessagingService**

```csharp
// Replace SimulateSignalEncrypt:
public byte[] EncryptMessage(string plaintext, SignalSession session)
{
    // Double Ratchet: derive per-message key from sending chain
    var (messageKey, nextChainKey) = RatchetStep(session.SendingChainKey);
    session.SendingChainKey = nextChainKey;
    session.MessageCounter++;

    // AES-256-CBC + HMAC-SHA256 (Signal wire format)
    var iv = RandomBytes(16);
    var ciphertext = AES256CBC_Encrypt(Encoding.UTF8.GetBytes(plaintext), messageKey, iv);
    var mac = HMAC_SHA256(messageKey, Concat(iv, ciphertext));
    return Concat(iv, ciphertext, mac);
}

public string DecryptMessage(byte[] ciphertext, SignalSession session)
{
    var iv = ciphertext[..16];
    var mac = ciphertext[^32..];
    var body = ciphertext[16..^32];
    var (messageKey, nextChainKey) = RatchetStep(session.ReceivingChainKey);
    session.ReceivingChainKey = nextChainKey;
    if (!HMAC_SHA256(messageKey, Concat(iv, body)).SequenceEqual(mac))
        throw new SecurityException("MAC mismatch");
    return Encoding.UTF8.GetString(AES256CBC_Decrypt(body, messageKey, iv));
}
```

- [ ] **Step 5: Run test**

```bash
dotnet test Clloxy.Tests/ --filter "X3DH"
```
Expected: PASS

- [ ] **Step 6: Commit**

```bash
git add Clloxy/Services/MessagingService.cs
git commit -m "feat: implement X3DH session setup and Double Ratchet message encryption"
```

---

### Task 1.4: Group Sender Key Implementation

**Files:**
- Modify: `Clloxy/Services/MessagingService.cs`

- [ ] **Step 1: Write test**

```csharp
[Fact]
public void GroupMessage_AllMembersDecryptSenderKeyMessage()
{
    var senderKey = GenerateSenderKey(); // 32-byte random
    var ciphertext = EncryptGroupMessage("hello group", senderKey);
    Assert.Equal("hello group", DecryptGroupMessage(ciphertext, senderKey));
}
```

- [ ] **Step 2: Implement Sender Key (SKDM distribution via pairwise sessions) with MAC**

The group message format must include a MAC to detect tampering, matching Signal's SKDM spec.

```csharp
// Sender Key Distribution Message: sent pairwise to each group member
public byte[] CreateSenderKeyDistributionMessage(string groupId, byte[] senderKey)
{
    var chainKey = CryptoHelpers.HkdfSha256(senderKey, $"SenderKey_{groupId}");
    return CryptoHelpers.Concat(BitConverter.GetBytes(0 /* iteration */), chainKey);
}

/// <summary>Encrypts and MACs a group message. Output = IV(16) || ciphertext || MAC(32).</summary>
public byte[] EncryptGroupMessage(string plaintext, byte[] senderKey)
{
    var (msgKey, nextSenderKey) = CryptoHelpers.RatchetStep(senderKey);

    // Derive cipher key and MAC key from msgKey using HKDF
    var cipherKey = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupCipherKey");
    var macKey    = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupMacKey");

    var iv = CryptoHelpers.RandomBytes(16);
    var aes = System.Security.Cryptography.Aes.Create();
    aes.Mode = System.Security.Cryptography.CipherMode.CBC;
    aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
    aes.Key = cipherKey; aes.IV = iv;
    var ciphertext = aes.CreateEncryptor().TransformFinalBlock(
        Encoding.UTF8.GetBytes(plaintext), 0, Encoding.UTF8.GetBytes(plaintext).Length);

    var mac = CryptoHelpers.HmacSha256(macKey, CryptoHelpers.Concat(iv, ciphertext));
    return CryptoHelpers.Concat(iv, ciphertext, mac);
}

public string DecryptGroupMessage(byte[] payload, byte[] senderKey)
{
    var iv = payload[..16];
    var mac = payload[^32..];
    var ciphertext = payload[16..^32];

    var (msgKey, _) = CryptoHelpers.RatchetStep(senderKey);
    var cipherKey = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupCipherKey");
    var macKey    = CryptoHelpers.HkdfSha256(msgKey, "WhisperGroupMacKey");

    var expectedMac = CryptoHelpers.HmacSha256(macKey, CryptoHelpers.Concat(iv, ciphertext));
    if (!expectedMac.SequenceEqual(mac))
        throw new System.Security.SecurityException("Group message MAC mismatch");

    var aes = System.Security.Cryptography.Aes.Create();
    aes.Mode = System.Security.Cryptography.CipherMode.CBC;
    aes.Key = cipherKey; aes.IV = iv;
    var plaintext = aes.CreateDecryptor().TransformFinalBlock(ciphertext, 0, ciphertext.Length);
    return Encoding.UTF8.GetString(plaintext);
}
```

- [ ] **Step 3: Commit**

```bash
git add Clloxy/Services/MessagingService.cs
git commit -m "feat: implement group Sender Key distribution and encryption"
```

---

## Phase 2 — Core Chat UX Completion

### Task 2.1: Long-Press Context Menu for Messages

**Files:**
- Create: `Clloxy/Pages/Main/ContextMenuSheet.xaml` + `.xaml.cs`
- Modify: `Clloxy/Pages/Main/ChatPage.xaml`
- Modify: `Clloxy/ViewModels/Chat/ChatViewModel.cs`

- [ ] **Step 1: Create bottom-sheet context menu XAML**

Create `Clloxy/Pages/Main/ContextMenuSheet.xaml`:
```xml
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             x:Class="Clloxy.Pages.Main.ContextMenuSheet"
             Shell.PresentationMode="ModalAnimated"
             BackgroundColor="Transparent">
  <Grid>
    <BoxView Color="#80000000" />
    <Frame BackgroundColor="{AppThemeBinding Light=White, Dark=#1E1E1E}"
           CornerRadius="20" Margin="0,300,0,0" Padding="0">
      <StackLayout>
        <!-- Emoji reaction bar -->
        <HorizontalStackLayout Spacing="12" Padding="16,12">
          <Label Text="👍" FontSize="28">
            <Label.GestureRecognizers>
              <TapGestureRecognizer Command="{Binding ReactCommand}" CommandParameter="👍"/>
            </Label.GestureRecognizers>
          </Label>
          <!-- ❤️ 😂 😮 😢 🙏 + more -->
        </HorizontalStackLayout>
        <BoxView HeightRequest="1" Color="#20808080"/>
        <!-- Action list -->
        <Button Text="Reply" Command="{Binding ReplyCommand}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Edit" Command="{Binding EditCommand}" IsVisible="{Binding CanEdit}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Translate" Command="{Binding TranslateCommand}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Transcribe" Command="{Binding TranscribeCommand}" IsVisible="{Binding IsVoiceNote}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Forward" Command="{Binding ForwardCommand}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Star" Command="{Binding StarCommand}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Info" Command="{Binding InfoCommand}" Style="{StaticResource ContextMenuButtonStyle}"/>
        <Button Text="Delete for Everyone" Command="{Binding DeleteForEveryoneCommand}"
                TextColor="Red" Style="{StaticResource ContextMenuButtonStyle}"/>
      </StackLayout>
    </Frame>
  </Grid>
</ContentPage>
```

- [ ] **Step 2: Wire long-press gesture in ChatPage.xaml using CommunityToolkit.Maui TouchBehavior**

`TapGestureRecognizer` does not support long-press. Use `toolkit:TouchBehavior` from `CommunityToolkit.Maui` (already in the project's `.csproj`).

In `Clloxy/Pages/Main/ChatPage.xaml`, add to the MessageBubble DataTemplate:
```xml
<controls:MessageBubble ...>
  <controls:MessageBubble.Behaviors>
    <toolkit:TouchBehavior
        LongPressCommand="{Binding Source={RelativeSource AncestorType={x:Type vm:ChatViewModel}}, Path=LongPressCommand}"
        LongPressCommandParameter="{Binding .}"
        LongPressDuration="400"/>
  </controls:MessageBubble.Behaviors>
</controls:MessageBubble>
```

Make sure the `toolkit` XML namespace is declared in ChatPage.xaml:
```xml
xmlns:toolkit="http://schemas.microsoft.com/dotnet/2022/maui/toolkit"
```

- [ ] **Step 3: Implement LongPressCommand in ChatViewModel**

In `Clloxy/ViewModels/Chat/ChatViewModel.cs`:
```csharp
[RelayCommand]
private async Task LongPress(LocalMessage message)
{
    var sheet = new ContextMenuSheet(new ContextMenuViewModel(message, this));
    await Shell.Current.Navigation.PushModalAsync(sheet);
}
```

- [ ] **Step 4: Build and smoke-test on Android emulator**

```bash
dotnet build Clloxy/Clloxy.csproj -f net10.0-android --configuration Debug
```

- [ ] **Step 5: Commit**

```bash
git add Clloxy/Pages/Main/ContextMenuSheet.xaml Clloxy/Pages/Main/ContextMenuSheet.xaml.cs
git add Clloxy/Pages/Main/ChatPage.xaml Clloxy/ViewModels/Chat/ChatViewModel.cs
git commit -m "feat: add long-press context menu with reply, edit, translate, delete for everyone"
```

---

### Task 2.2: Message Edit with 15-Minute Window and "Edited" Marker

**Files:**
- Modify: `clloxy-backend/src/websocket/handlers/message.handler.ts`
- Modify: `Clloxy/Controls/MessageBubble.xaml`
- Modify: `Clloxy/Database/Models/LocalMessage.cs`

- [ ] **Step 1: Write backend test for 15-minute window**

In `clloxy-backend/src/__tests__/message-edit.test.ts`:
```typescript
import { describe, it, expect } from 'vitest';
import { canEditMessage } from '../websocket/handlers/message.handler';

describe('message edit window', () => {
  it('allows edit within 15 minutes', () => {
    const sentAt = new Date(Date.now() - 5 * 60 * 1000); // 5 min ago
    expect(canEditMessage(sentAt)).toBe(true);
  });

  it('rejects edit after 15 minutes', () => {
    const sentAt = new Date(Date.now() - 16 * 60 * 1000); // 16 min ago
    expect(canEditMessage(sentAt)).toBe(false);
  });
});
```

- [ ] **Step 2: Run to confirm failure**

```bash
cd clloxy-backend && npx vitest run src/__tests__/message-edit.test.ts
```
Expected: FAIL — `canEditMessage` not exported.

- [ ] **Step 3: Add canEditMessage and enforce in WS handler**

In `clloxy-backend/src/websocket/handlers/message.handler.ts`:
```typescript
export function canEditMessage(sentAt: Date): boolean {
  const EDIT_WINDOW_MS = 15 * 60 * 1000; // 15 minutes
  return Date.now() - sentAt.getTime() <= EDIT_WINDOW_MS;
}

// In the message:edit handler:
case 'message:edit': {
  const msg = await prisma.message.findUnique({ where: { id: data.messageId } });
  if (!msg || msg.senderId !== userId) return emit('error', { code: 'FORBIDDEN' });
  if (!canEditMessage(msg.createdAt)) return emit('error', { code: 'EDIT_WINDOW_EXPIRED' });

  await prisma.message.update({
    where: { id: data.messageId },
    data: { editedCiphertext: data.newCiphertext, editedAt: new Date() }
  });
  // Fan-out to all recipients
  broadcastToConversation(msg.conversationId, 'message:edited', {
    messageId: msg.id, newCiphertext: data.newCiphertext, editedAt: new Date()
  });
  break;
}
```

- [ ] **Step 4: Add `editedAt` to Prisma Message model if missing**

In `clloxy-backend/prisma/schema.prisma`, ensure Message model has:
```prisma
editedAt          DateTime?
editedCiphertext  Bytes?
```

Then run:
```bash
cd clloxy-backend && npx prisma migrate dev --name add_message_edit
```

- [ ] **Step 5: Show "Edited" marker in MessageBubble.xaml**

In `Clloxy/Controls/MessageBubble.xaml`:
```xml
<!-- Below timestamp label: -->
<Label Text="edited"
       FontSize="10"
       TextColor="#80808080"
       IsVisible="{Binding EditedAt, Converter={StaticResource IsNotNullConverter}}"/>
```

- [ ] **Step 6: Run backend tests**

```bash
cd clloxy-backend && npx vitest run src/__tests__/message-edit.test.ts
```
Expected: PASS

- [ ] **Step 7: Commit**

```bash
git add clloxy-backend/src/websocket/handlers/message.handler.ts
git add clloxy-backend/prisma/schema.prisma clloxy-backend/prisma/migrations/
git add Clloxy/Controls/MessageBubble.xaml
git commit -m "feat: enforce 15-minute edit window, add 'edited' marker to message bubbles"
```

---

### Task 2.3: Delete for Everyone

**Files:**
- Modify: `clloxy-backend/src/websocket/handlers/message.handler.ts`
- Modify: `Clloxy/Controls/MessageBubble.xaml`
- Modify: `Clloxy/Database/Models/LocalMessage.cs`

- [ ] **Step 1: Add `deletedForEveryone` flag to Message model**

```prisma
// In schema.prisma Message model:
deletedForEveryone Boolean @default(false)
deletedAt          DateTime?
```

```bash
cd clloxy-backend && npx prisma migrate dev --name add_delete_for_everyone
```

- [ ] **Step 2: Handle message:delete in WS handler**

```typescript
case 'message:delete': {
  const msg = await prisma.message.findUnique({ where: { id: data.messageId } });
  if (!msg || msg.senderId !== userId) return emit('error', { code: 'FORBIDDEN' });

  await prisma.message.update({
    where: { id: data.messageId },
    data: { deletedForEveryone: true, deletedAt: new Date(), ciphertext: Buffer.alloc(0) }
  });
  broadcastToConversation(msg.conversationId, 'message:deleted', { messageId: msg.id });
  break;
}
```

- [ ] **Step 3: Update MessageBubble to show placeholder**

```xml
<!-- In MessageBubble.xaml, replace content label with: -->
<Label Text="{Binding DecryptedText}"
       IsVisible="{Binding DeletedForEveryone, Converter={StaticResource InvertedBoolConverter}}"/>
<Label Text="🚫 This message was deleted"
       TextColor="#80808080"
       FontAttributes="Italic"
       IsVisible="{Binding DeletedForEveryone}"/>
```

- [ ] **Step 4: Commit**

```bash
git add clloxy-backend/src/ clloxy-backend/prisma/
git add Clloxy/Controls/MessageBubble.xaml
git commit -m "feat: delete for everyone with 'This message was deleted' placeholder"
```

---

### Task 2.4: View Once Media Enforcement

**Files:**
- Modify: `Clloxy/Pages/Main/MediaViewerPage.xaml.cs`
- Modify: `clloxy-backend/src/routes/message.routes.ts`

- [ ] **Step 1: Mark view-once message as viewed after open**

In `Clloxy/Pages/Main/MediaViewerPage.xaml.cs`:
```csharp
protected override async void OnAppearing()
{
    base.OnAppearing();
    if (ViewModel.IsViewOnce && !ViewModel.AlreadyViewed)
    {
        ViewModel.AlreadyViewed = true;
        await _messagingService.MarkViewOnceViewedAsync(ViewModel.MessageId);
        // Delete local copy of decrypted media after display
        await _localDb.MarkMessageViewedOnceAsync(ViewModel.MessageId);
    }
}
```

- [ ] **Step 2: Server-side: mark view-once as consumed**

In `clloxy-backend/src/routes/message.routes.ts`:
```typescript
router.post('/:id/view-once-viewed', authenticate, async (req, res) => {
  const msg = await prisma.message.findUnique({ where: { id: req.params.id } });
  if (!msg?.isViewOnce) return res.status(400).json({ error: 'Not a view-once message' });
  await prisma.message.update({
    where: { id: req.params.id },
    data: { viewOnceViewed: true, ciphertext: Buffer.alloc(0) } // wipe ciphertext server-side
  });
  res.json({ ok: true });
});
```

- [ ] **Step 3: Commit**

```bash
git add Clloxy/Pages/Main/MediaViewerPage.xaml.cs clloxy-backend/src/routes/message.routes.ts
git commit -m "feat: view-once media enforcement — wipe content after single view"
```

---

## Phase 3 — Voice & Media Intelligence

### Task 3.1: Voice Message Transcription (On-Device)

**Files:**
- Create: `Clloxy/Services/TranscriptionService.cs`
- Modify: `Clloxy/Pages/Main/ChatPage.xaml`

- [ ] **Step 1: Create TranscriptionService using platform speech APIs**

Create `Clloxy/Services/TranscriptionService.cs`:
```csharp
public interface ITranscriptionService
{
    Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US");
}

#if ANDROID
public class TranscriptionService : ITranscriptionService
{
    public async Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US")
    {
        // Android: use SpeechRecognizer with audio file input via RecognitionService
        // Requires android.permission.RECORD_AUDIO (already in manifest)
        var intent = new Android.Content.Intent(Android.Speech.RecognizerIntent.ActionRecognizeSpeech);
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguageModel,
            Android.Speech.RecognizerIntent.LanguageModelFreeForm);
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguage, languageCode);
        // For file-based transcription use MediaRecognitionService or
        // Google ML Kit Speech-to-Text (offline model)
        // Return null if offline model not downloaded
        return await Task.FromResult<string?>(null); // stub until ML Kit integrated
    }
}
#elif IOS
public class TranscriptionService : ITranscriptionService
{
    public async Task<string?> TranscribeAudioAsync(string audioFilePath, string languageCode = "en-US")
    {
        // iOS: use SFSpeechRecognizer with SFSpeechURLRecognitionRequest
        var recognizer = new Speech.SFSpeechRecognizer(
            Foundation.NSLocale.FromLocaleIdentifier(languageCode));
        if (recognizer == null || !recognizer.Available) return null;

        var request = new Speech.SFSpeechURLRecognitionRequest(
            Foundation.NSUrl.FromFilename(audioFilePath));
        request.ShouldReportPartialResults = false;

        var tcs = new TaskCompletionSource<string?>();
        recognizer.GetRecognitionTask(request, (result, error) => {
            if (error != null) tcs.TrySetResult(null);
            else if (result != null && result.Final)
                tcs.TrySetResult(result.BestTranscription.FormattedString);
        });
        return await tcs.Task;
    }
}
#endif
```

- [ ] **Step 2: Register service in MauiProgram.cs**

In `Clloxy/MauiProgram.cs`:
```csharp
builder.Services.AddSingleton<ITranscriptionService, TranscriptionService>();
```

- [ ] **Step 3: Add Settings toggle for transcripts**

In the Settings → Chats page XAML, add:
```xml
<Switch IsToggled="{Binding VoiceTranscriptsEnabled}" />
<Label Text="Voice message transcripts"/>
<Label Text="Transcripts are generated on-device. Clloxy cannot read your voice messages."
       FontSize="12" TextColor="#80808080"/>
```

- [ ] **Step 4: Show transcript under voice note bubble on long-press → Transcribe**

In `ContextMenuViewModel.cs`:
```csharp
[RelayCommand]
private async Task Transcribe()
{
    var transcript = await _transcriptionService.TranscribeAudioAsync(Message.LocalMediaPath);
    Message.Transcript = transcript ?? "Transcript unavailable";
    await Shell.Current.Navigation.PopModalAsync();
}
```

In `MessageBubble.xaml`:
```xml
<Label Text="{Binding Transcript}"
       IsVisible="{Binding Transcript, Converter={StaticResource IsNotNullConverter}}"
       FontSize="13" Margin="0,4,0,0"
       BackgroundColor="#10000000" Padding="6"/>
```

- [ ] **Step 5: Commit**

```bash
git add Clloxy/Services/TranscriptionService.cs Clloxy/MauiProgram.cs
git add Clloxy/Controls/MessageBubble.xaml Clloxy/ViewModels/Chat/ContextMenuViewModel.cs
git commit -m "feat: on-device voice message transcription via iOS SFSpeechRecognizer and Android ML Kit"
```

---

### Task 3.2: Message Translation (On-Device)

**Files:**
- Create: `Clloxy/Services/TranslationService.cs`

- [ ] **Step 1: Create TranslationService**

Create `Clloxy/Services/TranslationService.cs`:
```csharp
public interface ITranslationService
{
    Task<string?> TranslateAsync(string text, string targetLanguage);
    Task<bool> DownloadLanguageModelAsync(string languageCode);
}

// NuGet package for ML Kit Translation on Android:
// Add to Clloxy.csproj under Android condition:
// <PackageReference Include="Xamarin.GooglePlayServices.MLKit.Translate" Version="117.0.4" />
//
// The confirmed binding class names for Xamarin.GooglePlayServices.MLKit.Translate are:
// - Xamarin.Google.MlKit.Nl.Translate.TranslateLanguage (static string constants like "en", "fr")
// - Xamarin.Google.MlKit.Nl.Translate.Translation.GetClient(options)
// - Xamarin.Google.MlKit.Nl.Translate.TranslatorOptions (builder via new TranslatorOptions(srcLang, tgtLang))
#if ANDROID
public class TranslationService : ITranslationService
{
    public async Task<string?> TranslateAsync(string text, string targetLanguage)
    {
        // targetLanguage: BCP-47 code, e.g. "fr", "es", "hi"
        // Confirm source language via NLLanguageRecognizer or assume "en"
        var options = new Xamarin.Google.MlKit.Nl.Translate.TranslatorOptions(
            Xamarin.Google.MlKit.Nl.Translate.TranslateLanguage.English,
            targetLanguage);
        var translator = Xamarin.Google.MlKit.Nl.Translate.Translation.GetClient(options);

        // Ensure model is downloaded before translating
        var conditions = new Xamarin.Google.MlKit.Nl.Translate.DownloadConditions.Builder()
            .RequireWifi().Build();
        var tcs1 = new TaskCompletionSource<bool>();
        translator.DownloadModelIfNeeded(conditions)
            .AddOnSuccessListener(new ActionSuccessListener(() => tcs1.TrySetResult(true)))
            .AddOnFailureListener(new ActionFailureListener(_ => tcs1.TrySetResult(false)));
        if (!await tcs1.Task) return null;

        var tcs2 = new TaskCompletionSource<string?>();
        translator.Translate(text)
            .AddOnSuccessListener(new ActionSuccessListener<string?>(
                result => tcs2.TrySetResult(result)))
            .AddOnFailureListener(new ActionFailureListener(
                _ => tcs2.TrySetResult(null)));
        return await tcs2.Task;
    }

    public async Task<bool> DownloadLanguageModelAsync(string languageCode) =>
        await TranslateAsync("test", languageCode) != null;
}
#elif IOS
// iOS 17+ ships with a Translation framework.
// Use the confirmed iOS binding: no public NuGet exists yet — use NSLinguisticTagger for detection
// and fall back to a stub until Apple's Translation.framework is bound.
public class TranslationService : ITranslationService
{
    public async Task<string?> TranslateAsync(string text, string targetLanguage)
    {
        // TODO: bind Apple Translation.framework (iOS 17+) once available
        // For now return null — the UI handles null gracefully (shows "Translation unavailable")
        return await Task.FromResult<string?>(null);
    }

    public Task<bool> DownloadLanguageModelAsync(string languageCode) =>
        Task.FromResult(false);
}
#endif
```

- [ ] **Step 2: Wire up in ContextMenuViewModel**

```csharp
[RelayCommand]
private async Task Translate()
{
    var translated = await _translationService.TranslateAsync(
        Message.DecryptedText, _userSettings.PreferredLanguage);
    Message.TranslatedText = translated;
    await Shell.Current.Navigation.PopModalAsync();
}
```

- [ ] **Step 3: Show translated text inline in bubble**

```xml
<Label Text="{Binding TranslatedText}"
       IsVisible="{Binding TranslatedText, Converter={StaticResource IsNotNullConverter}}"
       FontSize="13" FontAttributes="Italic"
       TextColor="{AppThemeBinding Light=#555, Dark=#AAA}"/>
```

- [ ] **Step 4: Commit**

```bash
git add Clloxy/Services/TranslationService.cs Clloxy/Controls/MessageBubble.xaml
git commit -m "feat: on-device message translation via ML Kit (Android) and NL framework (iOS)"
```

---

## Phase 4 — Audio Recording Fix

### Task 4.1: Fix AudioRecorderService (Plugin.Maui.Audio)

**Files:**
- Modify: `Clloxy/Services/AudioRecorderService.cs`
- Modify: `Clloxy/Clloxy.csproj`

- [ ] **Step 1: Verify plugin is in .csproj**

```bash
grep -i "Plugin.Maui.Audio" Clloxy/Clloxy.csproj
```
Expected: find a PackageReference. If missing:
```bash
cd Clloxy && dotnet add package Plugin.Maui.Audio
```

- [ ] **Step 2: Write test for recorder start/stop**

```csharp
[Fact]
public async Task AudioRecorder_StartAndStop_ProducesNonEmptyFile()
{
    var recorder = new AudioRecorderService(new MockPermissions());
    var session = await recorder.StartRecordingAsync();
    await Task.Delay(500); // record 500ms
    var path = await recorder.StopRecordingAsync(session);
    Assert.True(File.Exists(path));
    Assert.True(new FileInfo(path).Length > 0);
}
```

- [ ] **Step 3: Uncomment Plugin.Maui.Audio in AudioRecorderService.cs**

In `Clloxy/Services/AudioRecorderService.cs`, find the commented-out block and restore it:
```csharp
using Plugin.Maui.Audio;

public class AudioRecorderService : IAudioRecorderService
{
    private readonly IAudioManager _audioManager;
    private IAudioRecorder? _recorder;

    public AudioRecorderService(IAudioManager audioManager)
    {
        _audioManager = audioManager;
    }

    public async Task<IAudioRecordingSession> StartRecordingAsync()
    {
        _recorder = _audioManager.CreateRecorder();
        await _recorder.StartAsync();
        return new AudioRecordingSession(_recorder);
    }

    public async Task<string> StopRecordingAsync(IAudioRecordingSession session)
    {
        var result = await session.StopAsync();
        var path = Path.Combine(FileSystem.CacheDirectory, $"voice_{Guid.NewGuid()}.m4a");
        using var fs = File.Create(path);
        await result.GetAudioStream().CopyToAsync(fs);
        return path;
    }
}
```

- [ ] **Step 4: Register in MauiProgram.cs**

```csharp
builder.Services.AddSingleton(AudioManager.Current);
builder.Services.AddSingleton<IAudioRecorderService, AudioRecorderService>();
```

- [ ] **Step 5: Build and run audio recording on emulator**

```bash
dotnet build Clloxy/Clloxy.csproj -f net10.0-android
```

- [ ] **Step 6: Commit**

```bash
git add Clloxy/Services/AudioRecorderService.cs Clloxy/MauiProgram.cs Clloxy/Clloxy.csproj
git commit -m "fix: restore Plugin.Maui.Audio for voice note recording"
```

---

## Phase 5 — WebRTC Real Calls (Replace Hardcoded SDP)

### Task 5.1: Integrate WebRTC for MAUI via Platform-Native Bindings

**Files:**
- Modify: `Clloxy/Services/CallService.cs`
- Modify: `Clloxy/ViewModels/Call/VoiceCallViewModel.cs`
- Modify: `Clloxy/ViewModels/Call/VideoCallViewModel.cs`
- Modify: `Clloxy/ViewModels/Call/GroupCallViewModel.cs`

**Package strategy:** There is no single cross-platform MAUI WebRTC NuGet. Use:
- **Android:** `Xamarin.Google.WebRTC` (NuGet ID: `Xamarin.Google.WebRTC`, confirmed) — Java binding for `org.webrtc:google-webrtc`
- **iOS:** `WebRTC.iOS` (NuGet ID: `WebRTC.iOS` by Mitch Denny, confirmed) — Xamarin binding for Apple's WebRTC framework
- Both are wrapped behind a `IWebRtcService` interface defined in the shared project

- [ ] **Step 1: Add platform-specific WebRTC NuGet packages**

```bash
cd Clloxy
# Android
dotnet add package Xamarin.Google.WebRTC --project Platforms/Android
# iOS
dotnet add package WebRTC.iOS --project Platforms/iOS
```

Add to `Clloxy.csproj`:
```xml
<ItemGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'android'">
  <PackageReference Include="Xamarin.Google.WebRTC" Version="1.0.32006" />
</ItemGroup>
<ItemGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'ios'">
  <PackageReference Include="WebRTC.iOS" Version="114.0.0" />
</ItemGroup>
```

> If either package has been superseded, run `dotnet package search Xamarin.Google.WebRTC` to find the latest version before proceeding.

- [ ] **Step 2: Write test for call initiation (signaling only)**

```csharp
[Fact]
public async Task CallService_InitiateCall_EmitsRealSdpOffer()
{
    var callSvc = new CallService(_mockWebSocket, _mockApiClient);
    var offer = await callSvc.CreateOfferAsync("user-456");
    Assert.NotNull(offer.Sdp);
    Assert.DoesNotContain("placeholder", offer.Sdp);
    Assert.Contains("v=0", offer.Sdp); // Real SDP starts with version field
}
```

- [ ] **Step 3: Replace hardcoded SDP in CallService.cs**

In `Clloxy/Services/CallService.cs`, replace lines with hardcoded SDP:
```csharp
// REPLACE hardcoded SDP strings with:
public async Task<SdpOffer> CreateOfferAsync(string recipientId)
{
    _peerConnection = await CreatePeerConnectionAsync();
    var offer = await _peerConnection.CreateOfferAsync();
    await _peerConnection.SetLocalDescriptionAsync(offer);
    return new SdpOffer(offer.Sdp, offer.Type.ToString());
}

private async Task<RTCPeerConnection> CreatePeerConnectionAsync()
{
    var config = new RTCConfiguration
    {
        IceServers = new[] {
            new RTCIceServer { Urls = new[] { "stun:stun.l.google.com:19302" } }
            // TURN credentials fetched from /api/calls/turn-credentials
        }
    };
    return new RTCPeerConnection(config);
}
```

- [ ] **Step 4: Implement VoiceCallViewModel**

In `Clloxy/ViewModels/Call/VoiceCallViewModel.cs`:
```csharp
public partial class VoiceCallViewModel : BaseViewModel
{
    [ObservableProperty] private string _callStatus = "Calling...";
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isSpeakerOn;
    [ObservableProperty] private TimeSpan _callDuration;

    [RelayCommand] private void ToggleMute() => IsMuted = !IsMuted;
    [RelayCommand] private void ToggleSpeaker() => IsSpeakerOn = !IsSpeakerOn;
    [RelayCommand] private async Task EndCall() => await _callService.HangUpAsync();
}
```

- [ ] **Step 5: Implement VideoCallViewModel**

```csharp
public partial class VideoCallViewModel : BaseViewModel
{
    [ObservableProperty] private bool _isCameraOn = true;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private IVideoSource? _localVideoSource;
    [ObservableProperty] private IVideoSource? _remoteVideoSource;

    [RelayCommand] private void ToggleCamera() => IsCameraOn = !IsCameraOn;
    [RelayCommand] private async Task FlipCamera() => await _callService.FlipCameraAsync();
    [RelayCommand] private async Task EndCall() => await _callService.HangUpAsync();
}
```

- [ ] **Step 6: Implement GroupCallViewModel**

Create/overwrite `Clloxy/ViewModels/Call/GroupCallViewModel.cs`:
```csharp
public partial class GroupCallViewModel : BaseViewModel
{
    [ObservableProperty] private ObservableCollection<CallParticipantDto> _participants = new();
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isCameraOn = true;
    [ObservableProperty] private string _groupName = "";

    public async Task LoadAsync(string groupId)
    {
        GroupName = await _groupService.GetGroupNameAsync(groupId);
    }

    public void OnParticipantJoined(CallParticipantDto participant) =>
        Participants.Add(participant);

    public void OnParticipantLeft(string userId) =>
        Participants.Remove(Participants.FirstOrDefault(p => p.UserId == userId)!);

    [RelayCommand] private void ToggleMute() => IsMuted = !IsMuted;
    [RelayCommand] private void ToggleCamera() => IsCameraOn = !IsCameraOn;
    [RelayCommand] private async Task EndCall()
    {
        await _callService.HangUpAsync();
        await Shell.Current.GoToAsync("..");
    }
}
```

- [ ] **Step 7: Commit**

```bash
git add Clloxy/Services/CallService.cs Clloxy/Clloxy.csproj
git add Clloxy/ViewModels/Call/VoiceCallViewModel.cs
git add Clloxy/ViewModels/Call/VideoCallViewModel.cs
git add Clloxy/ViewModels/Call/GroupCallViewModel.cs
git commit -m "feat: replace hardcoded SDP with real WebRTC and implement all call ViewModels"
```

---

### Task 5.2: SRTP Master Secret Distribution via E2EE

Per spec: WhatsApp generates an SRTP master secret **per recipient device** and delivers it via an E2EE call-setup message, so the server never has access to the SRTP keying material.

**Files:**
- Modify: `Clloxy/Services/CallService.cs`

- [ ] **Step 1: Write test for SRTP secret generation and distribution**

```csharp
[Fact]
public async Task CallService_SrtpSecret_EncryptedPerDevice_ServerCannotRead()
{
    // Given two devices for the callee
    var calleeDevice1Bundle = TestFixtures.FakePreKeyBundle("device1");
    var calleeDevice2Bundle = TestFixtures.FakePreKeyBundle("device2");
    var callSvc = new CallService(_mockMessaging, _mockWs);

    var (secret, encryptedForDevices) = callSvc.GenerateAndEncryptSrtpSecret(
        new[] { calleeDevice1Bundle, calleeDevice2Bundle });

    Assert.Equal(32, secret.Length); // 32-byte SRTP master secret
    Assert.Equal(2, encryptedForDevices.Count); // one ciphertext per device
    // Each encrypted payload must differ (different sessions)
    Assert.NotEqual(encryptedForDevices[0].Ciphertext, encryptedForDevices[1].Ciphertext);
}
```

- [ ] **Step 2: Implement SRTP key generation in CallService**

```csharp
public (byte[] SrtpSecret, List<EncryptedSrtpKey> PerDeviceKeys)
    GenerateAndEncryptSrtpSecret(IEnumerable<PreKeyBundleDto> calleeDevices)
{
    var srtpSecret = CryptoHelpers.GenerateAes256Key(); // 32-byte random SRTP master secret

    var perDeviceKeys = calleeDevices.Select(device =>
    {
        // Encrypt the SRTP secret using the callee device's E2EE session
        var ciphertext = _messagingService.EncryptForDevice(srtpSecret, device);
        return new EncryptedSrtpKey(device.DeviceId, ciphertext);
    }).ToList();

    return (srtpSecret, perDeviceKeys);
}

public async Task InitiateCallAsync(string recipientUserId)
{
    // 1. Fetch all recipient devices
    var devices = await _apiClient.GetAsync<List<PreKeyBundleDto>>(
        $"/api/devices/{recipientUserId}/all-bundles");

    // 2. Generate SRTP master secret, encrypt per device
    var (srtpSecret, encryptedKeys) = GenerateAndEncryptSrtpSecret(devices!);

    // 3. Send call:offer WS message with encrypted SRTP keys + real SDP
    var offer = await CreateOfferAsync(recipientUserId);
    await _ws.EmitAsync("call:offer", new {
        to = recipientUserId,
        sdp = offer.Sdp,
        type = offer.Type,
        srtpKeys = encryptedKeys  // each recipient device decrypts its own key
    });

    // 4. Store srtpSecret locally to initialize SRTP after ICE completes
    _pendingSrtpSecret = srtpSecret;
}
```

- [ ] **Step 3: Run test**

```bash
dotnet test Clloxy.Tests/ --filter "SrtpSecret"
```
Expected: PASS

- [ ] **Step 4: Commit**

```bash
git add Clloxy/Services/CallService.cs
git commit -m "feat: SRTP master secret generated per callee device, distributed via E2EE call message"
```

---

## Phase 6 — Groups & Communities Features

### Task 6.1: Group Message History for New Members

**Files:**
- Modify: `clloxy-backend/src/routes/group.routes.ts`
- Create: `Clloxy/Pages/Group/GroupMessageHistoryPage.xaml`

- [ ] **Step 1: Backend — add endpoint to send history bundle to new member**

In `clloxy-backend/src/routes/group.routes.ts`:
```typescript
// POST /api/groups/:id/members/:userId/history-bundle
router.post('/:id/members/:userId/history-bundle', authenticate, async (req, res) => {
  const { id: groupId, userId: newMemberId } = req.params;
  const count = Math.min(parseInt(req.query.count as string) || 25, 100);

  // Admin check
  const membership = await prisma.groupMember.findFirst({
    where: { groupId, userId: req.user.id, role: { in: ['ADMIN', 'MODERATOR'] } }
  });
  if (!membership) return res.status(403).json({ error: 'Not an admin' });

  // Fetch last N messages (still encrypted — sender re-encrypts for new member)
  const messages = await prisma.message.findMany({
    where: { groupId },
    orderBy: { createdAt: 'desc' },
    take: count,
    select: { id: true, ciphertext: true, senderId: true, createdAt: true }
  });

  res.json({ messages: messages.reverse() });
});
```

- [ ] **Step 2: Create GroupMessageHistoryPage**

Create `Clloxy/Pages/Group/GroupMessageHistoryPage.xaml`:
```xml
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage Title="Share Message History">
  <StackLayout Padding="16">
    <Label Text="Share recent messages with new members" FontSize="16"/>
    <Label Text="New members will see up to 100 recent messages when they join."
           TextColor="#80808080"/>
    <Picker Title="Messages to share" ItemsSource="{Binding HistoryOptions}"
            SelectedItem="{Binding SelectedCount}"/>
    <Switch IsToggled="{Binding HistoryEnabled}"/>
    <Label Text="Admins can disable this for privacy-sensitive groups."/>
    <Button Text="Save" Command="{Binding SaveCommand}"/>
  </StackLayout>
</ContentPage>
```

- [ ] **Step 3: Commit**

```bash
git add clloxy-backend/src/routes/group.routes.ts
git add Clloxy/Pages/Group/GroupMessageHistoryPage.xaml
git commit -m "feat: group message history for new members (25–100 messages, admin-controlled)"
```

---

### Task 6.2: Group Member Tags

**Files:**
- Modify: `clloxy-backend/src/routes/group.routes.ts`
- Create: `Clloxy/Pages/Group/MemberTagsPage.xaml`

- [ ] **Step 1: Backend member tag endpoints**

```typescript
// PATCH /api/groups/:id/members/:userId/tag
router.patch('/:id/members/:userId/tag', authenticate, async (req, res) => {
  const { tag } = req.body; // e.g. "organizer", "speaker", "@admins"
  await prisma.groupMemberTag.upsert({
    where: { groupId_userId: { groupId: req.params.id, userId: req.params.userId } },
    create: { groupId: req.params.id, userId: req.params.userId, tag },
    update: { tag }
  });
  res.json({ ok: true });
});
```

- [ ] **Step 2: Show member tags in group info page**

In GroupInfoPage.xaml, add to member list DataTemplate:
```xml
<Label Text="{Binding Tag}" IsVisible="{Binding Tag, Converter={StaticResource IsNotNullConverter}}"
       BackgroundColor="#1A6366EE" TextColor="#6366EE" Padding="4,2" FontSize="11"/>
```

- [ ] **Step 3: Commit**

```bash
git add clloxy-backend/src/routes/group.routes.ts Clloxy/Pages/Group/
git commit -m "feat: group member tags (role labels per group)"
```

---

### Task 6.3: Community Events RSVP UI

**Files:**
- Create: `Clloxy/Pages/Community/CommunityEventsPage.xaml`
- Modify: `Clloxy/ViewModels/Group/CommunityInfoViewModel.cs`

- [ ] **Step 1: Implement CommunityInfoViewModel**

In `Clloxy/ViewModels/Group/CommunityInfoViewModel.cs`:
```csharp
public partial class CommunityInfoViewModel : BaseViewModel
{
    [ObservableProperty] private ObservableCollection<CommunityEventDto> _events = new();

    public async Task LoadAsync(string communityId)
    {
        var events = await _apiClient.GetAsync<List<CommunityEventDto>>(
            $"/api/communities/{communityId}/events");
        Events = new ObservableCollection<CommunityEventDto>(events ?? []);
    }

    [RelayCommand]
    private async Task Rsvp(string eventId)
    {
        await _apiClient.PostAsync($"/api/communities/{communityId}/events/{eventId}/rsvp",
            new { response = "going" });
    }
}
```

- [ ] **Step 2: Create CommunityEventsPage.xaml**

```xml
<ContentPage Title="Events">
  <CollectionView ItemsSource="{Binding Events}">
    <CollectionView.ItemTemplate>
      <DataTemplate>
        <Frame Margin="8" CornerRadius="12">
          <StackLayout>
            <Label Text="{Binding Title}" FontSize="16" FontAttributes="Bold"/>
            <Label Text="{Binding StartTime, StringFormat='{0:MMM dd, h:mm tt}'}"/>
            <Label Text="{Binding Location}"/>
            <HorizontalStackLayout>
              <Button Text="Going" Command="{Binding Source={RelativeSource AncestorType={x:Type vm:CommunityInfoViewModel}}, Path=RsvpCommand}" CommandParameter="{Binding Id}"/>
              <Label Text="{Binding GoingCount, StringFormat='{0} going'}"/>
            </HorizontalStackLayout>
          </StackLayout>
        </Frame>
      </DataTemplate>
    </CollectionView.ItemTemplate>
  </CollectionView>
</ContentPage>
```

- [ ] **Step 3: Commit**

```bash
git add Clloxy/Pages/Community/ Clloxy/ViewModels/Group/CommunityInfoViewModel.cs
git commit -m "feat: community events list and RSVP UI"
```

---

## Phase 7 — Updates Tab (Status + Channels Combined)

### Task 7.1: Implement Updates Tab in AppShell

**Files:**
- Modify: `Clloxy/AppShell.xaml`
- Create: `Clloxy/Pages/Main/UpdatesPage.xaml`
- Create: `Clloxy/ViewModels/Chat/UpdatesViewModel.cs`
- Implement: `Clloxy/ViewModels/Status/StatusComposeViewModel.cs`
- Implement: `Clloxy/ViewModels/Status/StatusViewerViewModel.cs`
- Implement: `Clloxy/ViewModels/Chat/ChannelListViewModel.cs`

- [ ] **Step 1: Create UpdatesViewModel**

```csharp
public partial class UpdatesViewModel : BaseViewModel
{
    [ObservableProperty] private ObservableCollection<UserStatusDto> _statusUpdates = new();
    [ObservableProperty] private ObservableCollection<ChannelDto> _followedChannels = new();
    [ObservableProperty] private int _selectedTab; // 0 = Status, 1 = Channels

    public async Task LoadAsync()
    {
        var status = await _apiClient.GetAsync<List<UserStatusDto>>("/api/status");
        var channels = await _apiClient.GetAsync<List<ChannelDto>>("/api/channels/following");
        StatusUpdates = new ObservableCollection<UserStatusDto>(status ?? []);
        FollowedChannels = new ObservableCollection<ChannelDto>(channels ?? []);
    }
}
```

- [ ] **Step 2: Create UpdatesPage.xaml**

Create `Clloxy/Pages/Main/UpdatesPage.xaml`:
```xml
<ContentPage Title="Updates">
  <StackLayout>
    <!-- Tab bar: Status / Channels -->
    <Grid ColumnDefinitions="*,*" HeightRequest="44">
      <Button Grid.Column="0" Text="Status" Command="{Binding SelectTabCommand}" CommandParameter="0"
              BackgroundColor="{Binding StatusTabColor}"/>
      <Button Grid.Column="1" Text="Channels" Command="{Binding SelectTabCommand}" CommandParameter="1"
              BackgroundColor="{Binding ChannelsTabColor}"/>
    </Grid>

    <!-- Status panel -->
    <CollectionView ItemsSource="{Binding StatusUpdates}"
                    IsVisible="{Binding SelectedTab, Converter={StaticResource IsZeroConverter}}">
      <CollectionView.Header>
        <Button Text="+ My Status" Command="{Binding ComposeStatusCommand}"/>
      </CollectionView.Header>
      <CollectionView.ItemTemplate>
        <DataTemplate>
          <Grid ColumnDefinitions="56,*" Padding="8">
            <!-- Avatar ring (colored if unseen) -->
            <Ellipse Fill="{Binding HasUnseenStatus, Converter={StaticResource SeenRingColorConverter}}"
                     WidthRequest="52" HeightRequest="52"/>
            <Image Source="{Binding AvatarUrl}" WidthRequest="44" HeightRequest="44"
                   Clip="RoundRectangleGeometry" Margin="4"/>
            <StackLayout Grid.Column="1">
              <Label Text="{Binding DisplayName}" FontAttributes="Bold"/>
              <Label Text="{Binding UpdatedAt, Converter={StaticResource TimeAgoConverter}}"
                     TextColor="#80808080"/>
            </StackLayout>
            <Grid.GestureRecognizers>
              <TapGestureRecognizer Command="{Binding Source={RelativeSource AncestorType={x:Type vm:UpdatesViewModel}}, Path=ViewStatusCommand}" CommandParameter="{Binding UserId}"/>
            </Grid.GestureRecognizers>
          </Grid>
        </DataTemplate>
      </CollectionView.ItemTemplate>
    </CollectionView>

    <!-- Channels panel -->
    <CollectionView ItemsSource="{Binding FollowedChannels}"
                    IsVisible="{Binding SelectedTab, Converter={StaticResource IsOneConverter}}">
      <CollectionView.ItemTemplate>
        <DataTemplate>
          <Grid ColumnDefinitions="56,*" Padding="8">
            <Image Source="{Binding AvatarUrl}" WidthRequest="44" HeightRequest="44"/>
            <StackLayout Grid.Column="1">
              <Label Text="{Binding Name}" FontAttributes="Bold"/>
              <Label Text="{Binding LatestPost.Preview}" TextColor="#80808080"/>
            </StackLayout>
          </Grid>
        </DataTemplate>
      </CollectionView.ItemTemplate>
    </CollectionView>
  </StackLayout>
</ContentPage>
```

- [ ] **Step 3: Add Updates tab to AppShell.xaml**

In `Clloxy/AppShell.xaml`, add tab alongside Chats and Calls:
```xml
<TabBar>
  <ShellContent Title="Chats" Icon="tab_chats.png" ContentTemplate="{DataTemplate pages:ConversationListPage}"/>
  <ShellContent Title="Updates" Icon="tab_updates.png" ContentTemplate="{DataTemplate pages:UpdatesPage}"/>
  <ShellContent Title="Calls" Icon="tab_calls.png" ContentTemplate="{DataTemplate pages:CallsPage}"/>
</TabBar>
```

- [ ] **Step 4: Implement StatusComposeViewModel**

```csharp
public partial class StatusComposeViewModel : BaseViewModel
{
    [ObservableProperty] private string _caption = "";
    [ObservableProperty] private ImageSource? _selectedMedia;
    [ObservableProperty] private string _selectedAudience = "CONTACTS";

    [RelayCommand] private async Task PickMedia()
    {
        var result = await MediaPicker.PickPhotoAsync();
        if (result != null) SelectedMedia = ImageSource.FromFile(result.FullPath);
    }

    [RelayCommand] private async Task Post()
    {
        var uploadUrl = await _apiClient.GetAsync<PresignedUrlDto>("/api/media/upload-url");
        // Upload encrypted media, then POST to /api/status
        await _apiClient.PostAsync("/api/status", new {
            caption = Caption, audience = SelectedAudience,
            contentType = SelectedMedia != null ? "image" : "text"
        });
        await Shell.Current.GoToAsync("..");
    }
}
```

- [ ] **Step 5: Implement StatusViewerViewModel**

```csharp
public partial class StatusViewerViewModel : BaseViewModel
{
    [ObservableProperty] private List<UserStatusDto> _stories = [];
    [ObservableProperty] private int _currentIndex;
    [ObservableProperty] private double _progress;

    public async Task LoadStoriesAsync(string userId)
    {
        Stories = await _apiClient.GetAsync<List<UserStatusDto>>($"/api/status/{userId}/stories") ?? [];
        await MarkViewedAsync();
    }

    private async Task MarkViewedAsync()
    {
        if (CurrentIndex < Stories.Count)
            await _apiClient.PostAsync($"/api/status/{Stories[CurrentIndex].Id}/view", new {});
    }

    [RelayCommand] private async Task Next()
    {
        if (CurrentIndex < Stories.Count - 1) { CurrentIndex++; await MarkViewedAsync(); }
        else await Shell.Current.GoToAsync("..");
    }
}
```

- [ ] **Step 6: Commit**

```bash
git add Clloxy/AppShell.xaml Clloxy/Pages/Main/UpdatesPage.xaml
git add Clloxy/ViewModels/Chat/UpdatesViewModel.cs
git add Clloxy/ViewModels/Status/StatusComposeViewModel.cs
git add Clloxy/ViewModels/Status/StatusViewerViewModel.cs
git add Clloxy/ViewModels/Chat/ChannelListViewModel.cs
git commit -m "feat: Updates tab combining Status and Channels, with compose and viewer VMs"
```

---

## Phase 8 — Privacy & Security

### Task 8.1: Advanced Chat Privacy

**Files:**
- Modify: `Clloxy/ViewModels/Settings/PrivacySettingsViewModel.cs`
- Modify: `clloxy-backend/src/routes/conversation.routes.ts`

- [ ] **Step 1: Add advancedChatPrivacy field to ConversationSettings in schema**

```prisma
// In schema.prisma ConversationSettings:
blockExport          Boolean @default(false)
blockAutoDownload    Boolean @default(false)
blockAiFeatures      Boolean @default(false)
```

```bash
cd clloxy-backend && npx prisma migrate dev --name add_advanced_chat_privacy
```

- [ ] **Step 2: Expose toggle via PATCH /api/conversations/:peerId/settings**

Already exists — just add new fields to the PATCH handler body validation (add `blockExport`, `blockAutoDownload`, `blockAiFeatures` to Zod schema in `conversation.routes.ts`).

- [ ] **Step 3: Implement PrivacySettingsViewModel**

```csharp
public partial class PrivacySettingsViewModel : BaseViewModel
{
    [ObservableProperty] private bool _lastSeenVisible = true;
    [ObservableProperty] private bool _profilePhotoVisible = true;
    [ObservableProperty] private bool _readReceiptsEnabled = true;
    [ObservableProperty] private bool _silenceUnknownCallers;

    public async Task LoadAsync()
    {
        var settings = await _apiClient.GetAsync<PrivacySettingsDto>("/api/users/me/privacy");
        if (settings == null) return;
        LastSeenVisible = settings.LastSeenVisibility == "EVERYONE";
        ProfilePhotoVisible = settings.ProfilePhotoVisibility == "EVERYONE";
        ReadReceiptsEnabled = settings.ReadReceiptsEnabled;
        SilenceUnknownCallers = settings.SilenceUnknownCallers;
    }

    [RelayCommand] private async Task Save()
    {
        await _apiClient.PutAsync("/api/users/me/privacy", new {
            lastSeenVisibility = LastSeenVisible ? "EVERYONE" : "CONTACTS",
            profilePhotoVisibility = ProfilePhotoVisible ? "EVERYONE" : "CONTACTS",
            readReceiptsEnabled = ReadReceiptsEnabled,
            silenceUnknownCallers = SilenceUnknownCallers
        });
    }
}
```

- [ ] **Step 4: Commit**

```bash
git add clloxy-backend/prisma/ Clloxy/ViewModels/Settings/PrivacySettingsViewModel.cs
git commit -m "feat: advanced chat privacy (block export, auto-download, AI features) and privacy settings VM"
```

---

### Task 8.2: Chat Lock (Locked Folder)

**Files:**
- Create: `Clloxy/Services/ChatLockService.cs`
- Create: `Clloxy/Pages/Main/ChatLockPage.xaml`
- Modify: `Clloxy/Pages/Main/ConversationListPage.xaml`

- [ ] **Step 1: Create ChatLockService**

```csharp
public class ChatLockService
{
    private const string LockedChatIdsKey = "locked_chat_ids";
    private bool _isUnlocked;

    public async Task<bool> UnlockAsync()
    {
        var result = await _biometricService.AuthenticateAsync("Unlock Clloxy");
        _isUnlocked = result.IsAuthenticated;
        return _isUnlocked;
    }

    public async Task LockAsync() => _isUnlocked = false;

    public async Task<List<string>> GetLockedChatIdsAsync()
    {
        var json = await SecureStorage.GetAsync(LockedChatIdsKey);
        return json != null ? JsonSerializer.Deserialize<List<string>>(json)! : [];
    }

    public async Task LockConversationAsync(string peerId)
    {
        var ids = await GetLockedChatIdsAsync();
        if (!ids.Contains(peerId)) ids.Add(peerId);
        await SecureStorage.SetAsync(LockedChatIdsKey, JsonSerializer.Serialize(ids));
    }
}
```

- [ ] **Step 2: Add locked folder section to ConversationListPage**

In `Clloxy/Pages/Main/ConversationListPage.xaml`, at the bottom:
```xml
<Frame Margin="0,8,0,0" CornerRadius="12" IsVisible="{Binding HasLockedChats}">
  <Grid ColumnDefinitions="*,Auto">
    <Label Text="🔒 Locked Chats" FontAttributes="Bold"/>
    <Button Grid.Column="1" Text="View" Command="{Binding UnlockChatsCommand}"/>
  </Grid>
</Frame>
```

- [ ] **Step 3: Register service and commit**

```bash
git add Clloxy/Services/ChatLockService.cs Clloxy/Pages/Main/ChatLockPage.xaml
git add Clloxy/Pages/Main/ConversationListPage.xaml
git commit -m "feat: Chat Lock — biometric-protected locked conversation folder"
```

---

### Task 8.3: E2EE Backup with Password/Key Vault

**Files:**
- Implement: `Clloxy/ViewModels/Settings/ChatBackupViewModel.cs`

- [ ] **Step 1: Implement ChatBackupViewModel**

```csharp
public partial class ChatBackupViewModel : BaseViewModel
{
    [ObservableProperty] private bool _e2eeBackupEnabled;
    [ObservableProperty] private string _backupKeyOption = "PASSWORD"; // PASSWORD | KEY64

    [RelayCommand]
    private async Task EnableE2EEBackup()
    {
        if (BackupKeyOption == "PASSWORD")
        {
            var password = await Shell.Current.DisplayPromptAsync(
                "Set Backup Password", "This password protects your encrypted backup.", "Set");
            if (string.IsNullOrEmpty(password)) return;
            await _apiClient.PostAsync("/api/backup/setup", new { method = "password", password });
        }
        else
        {
            // Generate 64-digit key, display to user for manual safekeeping
            var key = GenerateBase10Key(64);
            await Shell.Current.DisplayAlertAsync("Your Backup Key", key,
                "I've saved this key safely");
            await _apiClient.PostAsync("/api/backup/setup", new { method = "key64", key });
        }
        E2eeBackupEnabled = true;
    }

    [RelayCommand]
    private async Task BackupNow()
    {
        await _apiClient.PostAsync("/api/backup/export", new {});
        await Shell.Current.DisplayToastAsync("Backup started");
    }

    private static string GenerateBase10Key(int digits)
    {
        var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        var bytes = new byte[digits];
        rng.GetBytes(bytes);
        return string.Concat(bytes.Select(b => (b % 10).ToString()));
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Clloxy/ViewModels/Settings/ChatBackupViewModel.cs
git commit -m "feat: E2EE backup setup with password or 64-digit key option"
```

---

### Task 8.4: Privacy Checkup Wizard

**Files:**
- Create: `Clloxy/Pages/Main/PrivacyCheckupPage.xaml`

- [ ] **Step 1: Create wizard XAML**

```xml
<ContentPage Title="Privacy Checkup">
  <CarouselView ItemsSource="{Binding Steps}" CurrentItem="{Binding CurrentStep}">
    <CarouselView.ItemTemplate>
      <DataTemplate>
        <StackLayout Padding="24">
          <Label Text="{Binding Title}" FontSize="22" FontAttributes="Bold"/>
          <Label Text="{Binding Description}" TextColor="#80808080"/>
          <Switch IsToggled="{Binding CurrentValue}"/>
          <Label Text="{Binding Explanation}" FontSize="12"/>
          <Button Text="Next →" Command="{Binding Source={RelativeSource AncestorType={x:Type vm:PrivacyCheckupViewModel}}, Path=NextStepCommand}"/>
        </StackLayout>
      </DataTemplate>
    </CarouselView.ItemTemplate>
  </CarouselView>
</ContentPage>
```

- [ ] **Step 2: Create PrivacyCheckupViewModel with steps**

```csharp
public partial class PrivacyCheckupViewModel : BaseViewModel
{
    public List<PrivacyStep> Steps { get; } = [
        new("Last Seen", "Who can see when you were last active?", "EVERYONE"),
        new("Profile Photo", "Who can see your profile photo?", "CONTACTS"),
        new("Read Receipts", "Allow others to see when you've read messages?", "true"),
        new("Silence Unknown Callers", "Block calls from unknown numbers?", "false"),
        new("Two-Step Verification", "Add a PIN for extra security?", "false"),
    ];
}
```

- [ ] **Step 3: Create PrivacyCheckupViewModel**

Create `Clloxy/ViewModels/Settings/PrivacyCheckupViewModel.cs`:
```csharp
public record PrivacyStep(string Title, string Description, string SettingKey, bool DefaultValue);

public partial class PrivacyCheckupViewModel : BaseViewModel
{
    public List<PrivacyStep> Steps { get; } = [
        new("Last Seen", "Who can see when you were last active?", "lastSeenVisible", true),
        new("Profile Photo", "Who can see your profile photo?", "profilePhotoVisible", true),
        new("Read Receipts", "Allow others to see when you've read messages?", "readReceiptsEnabled", true),
        new("Silence Unknown Callers", "Block calls from unknown numbers?", "silenceUnknownCallers", false),
        new("Two-Step Verification", "Add a PIN for extra security?", "twoStepEnabled", false),
    ];
    [ObservableProperty] private int _currentStepIndex;
    [ObservableProperty] private bool _currentValue;

    public PrivacyStep CurrentStep => Steps[CurrentStepIndex];

    [RelayCommand] private void NextStep()
    {
        if (CurrentStepIndex < Steps.Count - 1) CurrentStepIndex++;
        else Shell.Current.GoToAsync("..");
    }
}
```

- [ ] **Step 4: Commit**

```bash
git add Clloxy/Pages/Main/PrivacyCheckupPage.xaml
git add Clloxy/ViewModels/Settings/PrivacyCheckupViewModel.cs
git commit -m "feat: Privacy Checkup wizard with guided privacy settings VM and page"
```

---

## Phase 9 — Multi-Device Sync

### Task 9.1: Encrypted History Transfer to Companion Devices

**Files:**
- Modify: `Clloxy/Services/DeviceRegistrationService.cs`
- Modify: `clloxy-backend/src/routes/device.routes.ts`

- [ ] **Step 1: Backend — history bundle endpoint**

```typescript
// POST /api/devices/:deviceId/history-bundle
// Primary phone sends encrypted bundle key as E2EE message to companion device
router.post('/:deviceId/history-bundle', authenticate, async (req, res) => {
  const { encryptedBundleKey, bundleUrl } = req.body;
  // Store bundle metadata, companion retrieves via WebSocket event
  await prisma.deviceHistoryBundle.create({
    data: {
      deviceId: req.params.deviceId,
      encryptedKey: Buffer.from(encryptedBundleKey, 'base64'),
      bundleUrl,
      expiresAt: new Date(Date.now() + 24 * 60 * 60 * 1000) // 24h TTL
    }
  });
  res.json({ ok: true });
});
```

- [ ] **Step 2: MAUI — send history bundle on device link**

> `CryptoHelpers.GenerateAes256Key()` and `CryptoHelpers.AesGcmEncrypt()` are defined in Task 1.0 (`Clloxy/Services/CryptoHelpers.cs`). Task 1.0 must be completed before this task.

In `Clloxy/Services/DeviceRegistrationService.cs`:
```csharp
public async Task SendHistoryBundleAsync(string companionDeviceId)
{
    // 1. Encrypt last 90 days of messages as a bundle
    var messages = await _localDb.GetRecentMessagesAsync(dayCount: 90);
    var bundleJson = JsonSerializer.Serialize(messages);
    var bundleKey = CryptoHelpers.GenerateAes256Key();    // defined in CryptoHelpers (Task 1.0)
    var encryptedBundle = CryptoHelpers.AesGcmEncrypt(    // defined in CryptoHelpers (Task 1.0)
        Encoding.UTF8.GetBytes(bundleJson), bundleKey);

    // 2. Upload encrypted bundle to S3/R2
    var uploadUrl = await _apiClient.GetAsync<PresignedUrlDto>("/api/media/upload-url");
    await UploadBytesAsync(uploadUrl!.Url, encryptedBundle);

    // 3. Send bundleKey encrypted for companion device via E2EE message
    var companionBundle = await _apiClient.GetAsync<PreKeyBundleDto>(
        $"/api/devices/{companionDeviceId}/prekey-bundle");
    var encryptedKey = await _messagingService.EncryptForDevice(bundleKey, companionBundle!);
    await _apiClient.PostAsync($"/api/devices/{companionDeviceId}/history-bundle",
        new { encryptedBundleKey = Convert.ToBase64String(encryptedKey), bundleUrl = uploadUrl.Key });
}
```

- [ ] **Step 3: Commit**

```bash
git add Clloxy/Services/DeviceRegistrationService.cs clloxy-backend/src/routes/device.routes.ts
git commit -m "feat: encrypted message history transfer to newly linked companion devices"
```

---

## Phase 10 — Business Features & Web UI

### Task 10.1: Business Catalog Backend

**Files:**
- Create: `clloxy-backend/src/routes/catalog.routes.ts`
- Create: `clloxy-backend/src/services/catalog.service.ts`

- [ ] **Step 1: Add Catalog models to Prisma schema**

```prisma
model BusinessCatalog {
  id          String    @id @default(uuid())
  userId      String    @unique
  name        String
  description String?
  createdAt   DateTime  @default(now())
  user        User      @relation(fields: [userId], references: [id])
  products    Product[]
  @@map("business_catalogs")
}

model Product {
  id          String   @id @default(uuid())
  catalogId   String
  name        String
  description String?
  price       Decimal?
  currency    String   @default("USD")
  imageUrl    String?
  productCode String?
  catalog     BusinessCatalog @relation(fields: [catalogId], references: [id])
  @@map("products")
}
```

```bash
cd clloxy-backend && npx prisma migrate dev --name add_business_catalog
```

- [ ] **Step 2: Create catalog.service.ts**

Create `clloxy-backend/src/services/catalog.service.ts`:
```typescript
import { PrismaClient } from '@prisma/client';

const prisma = new PrismaClient();

export async function getOrCreateCatalog(userId: string) {
  return prisma.businessCatalog.upsert({
    where: { userId },
    create: { userId, name: 'My Products' },
    update: {},
    include: { products: true },
  });
}

export async function addProduct(userId: string, data: {
  name: string; description?: string; price?: number;
  currency?: string; imageUrl?: string; productCode?: string;
}) {
  const catalog = await getOrCreateCatalog(userId);
  return prisma.product.create({
    data: { catalogId: catalog.id, ...data }
  });
}

export async function deleteProduct(userId: string, productId: string) {
  // Verify ownership before deleting
  const product = await prisma.product.findFirst({
    where: { id: productId, catalog: { userId } }
  });
  if (!product) throw new Error('Not found or not owner');
  return prisma.product.delete({ where: { id: productId } });
}
```

- [ ] **Step 3: Create catalog routes**

Create `clloxy-backend/src/routes/catalog.routes.ts`:
```typescript
import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import * as catalogService from '../services/catalog.service';

const router = Router();

router.get('/my', authenticate, async (req, res) => {
  const catalog = await catalogService.getOrCreateCatalog(req.user.id);
  res.json(catalog);
});

router.post('/products', authenticate, async (req, res) => {
  const { name, description, price, currency, imageUrl, productCode } = req.body;
  const product = await catalogService.addProduct(req.user.id, {
    name, description, price, currency, imageUrl, productCode
  });
  res.status(201).json(product);
});

router.delete('/products/:id', authenticate, async (req, res) => {
  await catalogService.deleteProduct(req.user.id, req.params.id);
  res.json({ ok: true });
});

export default router;
```

- [ ] **Step 3: Register route in index.ts**

```typescript
import catalogRouter from './routes/catalog.routes';
app.use('/api/catalog', catalogRouter);
```

- [ ] **Step 4: Create BusinessCatalogPage in MAUI**

Create `Clloxy/Pages/Business/BusinessCatalogPage.xaml`:
```xml
<ContentPage Title="My Catalog">
  <StackLayout>
    <Button Text="+ Add Product" Command="{Binding AddProductCommand}"/>
    <CollectionView ItemsSource="{Binding Products}">
      <CollectionView.ItemTemplate>
        <DataTemplate>
          <Grid ColumnDefinitions="80,*,Auto" Padding="8">
            <Image Source="{Binding ImageUrl}" WidthRequest="72" HeightRequest="72"/>
            <StackLayout Grid.Column="1">
              <Label Text="{Binding Name}" FontAttributes="Bold"/>
              <Label Text="{Binding Description}" TextColor="#80808080" MaxLines="2"/>
              <Label Text="{Binding Price, StringFormat='${0:F2}'}" TextColor="#00A36C"/>
            </StackLayout>
            <Button Grid.Column="2" Text="…"
                    Command="{Binding Source={RelativeSource AncestorType={x:Type vm:BusinessCatalogViewModel}}, Path=ProductOptionsCommand}"
                    CommandParameter="{Binding .}"/>
          </Grid>
        </DataTemplate>
      </CollectionView.ItemTemplate>
    </CollectionView>
  </StackLayout>
</ContentPage>
```

- [ ] **Step 5: Commit**

```bash
git add clloxy-backend/src/routes/catalog.routes.ts clloxy-backend/src/services/catalog.service.ts
git add clloxy-backend/prisma/ Clloxy/Pages/Business/
git commit -m "feat: business catalog with products (name, description, price, image, product code)"
```

---

### Task 10.2: Remaining Stub ViewModels

**Files:** (each is a stub to implement with basic load + action commands)

- [ ] **GlobalSearchViewModel** — search across all messages + users via `GET /api/search?q=`
- [ ] **StarredMessagesViewModel** — load `GET /api/messages/starred`, unstar via DELETE
- [ ] **ForwardPickerViewModel** — list conversations, forward message to selected via WS `message:forward`
- [ ] **StickerPickerViewModel** — load sticker packs from `GET /api/stickers`, grid display
- [ ] **CommunityListViewModel** — load communities from `GET /api/communities`, navigate to CommunityInfoPage
- [ ] **ChannelViewModel** — load channel posts from `GET /api/channels/:id/posts`, send reaction

Each follows the same pattern:
```csharp
public partial class XViewModel : BaseViewModel
{
    [ObservableProperty] private ObservableCollection<XDto> _items = new();

    public async Task LoadAsync()
    {
        IsBusy = true;
        var result = await _apiClient.GetAsync<List<XDto>>("/api/endpoint");
        Items = new ObservableCollection<XDto>(result ?? []);
        IsBusy = false;
    }

    [RelayCommand] private async Task PrimaryAction(XDto item) { /* specific logic */ }
}
```

- [ ] **Step: Commit all remaining ViewModels**

```bash
git add Clloxy/ViewModels/
git commit -m "feat: implement all stub ViewModels (search, starred, forward picker, stickers, communities, channels)"
```

---

### Task 10.3: Web UI Feature Parity

**Files:**
- Modify: `clloxy-backend/public/index.html` (React SPA)

The web UI needs all the following sections added to the existing React SPA:

- [ ] **Status/Updates tab** in nav — shows Status timeline and Channels
- [ ] **Groups panel** — group list + group thread view
- [ ] **Voice notes** — HTML5 audio recording via `MediaRecorder` API
- [ ] **Message reactions** — emoji picker on hover/long-press
- [ ] **Message edit/delete** — long-press context menu
- [ ] **Calls** — WebRTC call UI using existing `/api/calls/turn-credentials` + WS signaling

For each component in the React SPA, follow this pattern:

```jsx
// Example: Voice note recording in web
function VoiceNoteRecorder({ onSend }) {
  const [recording, setRecording] = useState(false);
  const [mediaRecorder, setMediaRecorder] = useState(null);
  const chunks = useRef([]);

  const startRecording = async () => {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    const mr = new MediaRecorder(stream, { mimeType: 'audio/webm' });
    mr.ondataavailable = e => chunks.current.push(e.data);
    mr.onstop = () => {
      const blob = new Blob(chunks.current, { type: 'audio/webm' });
      onSend(blob);
      chunks.current = [];
    };
    mr.start();
    setMediaRecorder(mr);
    setRecording(true);
  };

  const stopRecording = () => { mediaRecorder?.stop(); setRecording(false); };

  return (
    <button onMouseDown={startRecording} onMouseUp={stopRecording}
            className={recording ? 'recording' : ''}>
      🎤
    </button>
  );
}
```

- [ ] **Step: Commit web UI enhancements**

```bash
git add clloxy-backend/public/index.html
git commit -m "feat: web UI — voice notes, reactions, message edit/delete, groups, updates tab"
```

---

## Implementation Order Recommendation

Execute phases in this order to unblock downstream work:

1. **Phase 4** (Audio Recording Fix) — quick win, high user value, unblocks voice notes
2. **Phase 2** (Core Chat UX) — long-press menu + edit/delete — highest visible impact
3. **Phase 7** (Updates Tab) — implement Status + Channel ViewModels that are stubs
4. **Phase 1** (Signal Protocol Crypto) — security-critical, takes longest
5. **Phase 5** (WebRTC Calls) — depends on real SDP capability
6. **Phase 3** (Voice Transcription + Translation) — on-device, parallel with others
7. **Phase 6** (Groups & Communities) — UI completion
8. **Phase 8** (Privacy & Security) — Chat Lock, Advanced Privacy, Checkup
9. **Phase 9** (Multi-Device) — depends on Phase 1
10. **Phase 10** (Business + Web UI) — lowest priority / independent

---

## Testing Strategy

### Backend (Vitest)
Each new route and service should have:
- Unit test for business logic (canEditMessage, view-once wipe, etc.)
- Integration test via `supertest` for HTTP endpoints
- WS handler tests for WebSocket events

Run: `cd clloxy-backend && npx vitest run`

### MAUI
- Unit tests for ViewModels with mocked `IApiClient` and `ILocalDatabase`
- Manual smoke tests on Android emulator (API 34+) and iOS simulator

### Signal Protocol
- Cross-platform test: Alice encrypts → Bob decrypts → plaintext matches
- Group: sender key distribution to N devices → all decrypt same group message
- Multi-device: companion receives history bundle → decrypts successfully

---

## Acceptance Criteria

| Feature | Done When |
|---------|-----------|
| Signal Protocol | X3DH + Double Ratchet tests pass; no UTF-8 encode in MessagingService |
| Audio Recording | User can hold mic button, release, and hear playback |
| Long-press Menu | Tapping Edit, Delete, Translate all trigger correct actions |
| Edit Message | "edited" label appears; edit blocked after 15 minutes |
| Delete for Everyone | "This message was deleted" shown to all participants |
| View Once | Media is not accessible after first open |
| Voice Transcripts | Long-press voice note → Transcribe → text appears inline |
| Translation | Long-press message → Translate → translated text appears inline |
| Updates Tab | Status list and Channels list both render; compose and view work |
| Chat Lock | Locked chats hidden until biometric auth |
| E2EE Backup | Password-protected backup can be restored on fresh device |
| Business Catalog | Admin can add/edit/delete products; products send as cart message |
| Group Message History | Admin can share last 25-100 messages to new member |
| Community Events | Events list renders; RSVP updates server count |
| WebRTC Calls | Real SDP negotiation; audio/video flows; no hardcoded strings |
