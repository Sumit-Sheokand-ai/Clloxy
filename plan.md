# LinkUp: Full Implementation Plan

## Context
LinkUp is a WhatsApp-like E2EE messaging app (.NET MAUI 10 + Node.js/TypeScript backend). Exploration reveals two systemic gaps:
1. **Prisma schema is severely incomplete** — 20+ tables used via raw SQL in routes have no Prisma model definitions, causing schema drift and blocking future migrations.
2. **MAUI frontend has placeholder/no-op crypto** — `SimulateSignalEncrypt/Decrypt` is just UTF-8 encode/decode, `SignalProtocolService` uses P-256 instead of Curve25519, HMAC-SHA256 instead of Ed25519, `CallService` has hardcoded SDP strings, and `AudioRecorderService` has Plugin.Maui.Audio commented out.

Everything else (UI, routes, WebSocket handlers, push, presence, media) is well-structured and mostly complete.

---

## Critical Files

### Backend
| File | Issue |
|------|-------|
| `linkup-backend/prisma/schema.prisma` | Only 9 models; 25+ tables used in raw SQL are missing |
| `linkup-backend/migrations/` | Only 002 migrations; no schema for channels, statuses, communities etc. |
| `linkup-backend/src/services/scheduler.service.ts` | Only handles scheduled_messages; missing expiry cleanup |
| `linkup-backend/src/routes/groupcall.routes.ts` | Stub only |
| `linkup-backend/src/routes/device.routes.ts` | Missing multi-device linking endpoints |

### Frontend (MAUI)
| File | Issue |
|------|-------|
| `LinkUp/Services/SignalProtocolService.cs` | Uses P-256, not Curve25519; HMAC-SHA256 instead of Ed25519 |
| `LinkUp/Services/MessagingService.cs` | Lines 273-277: SimulateSignalEncrypt/Decrypt are no-op UTF-8 encode |
| `LinkUp/Services/CallService.cs` | Lines 32, 43: hardcoded placeholder SDP strings |
| `LinkUp/Services/AudioRecorderService.cs` | Plugin.Maui.Audio commented out |
| `LinkUp/Pages/Settings/LinkedDevicesPage.xaml.cs` | InitializeComponent() only — complete stub |
| `LinkUp/ViewModels/Status/StatusComposeViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Status/StatusViewerViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Chat/ChannelViewModel.cs` | Partial |
| `LinkUp/ViewModels/Chat/ChannelListViewModel.cs` | Partial |
| `LinkUp/ViewModels/Group/CommunityListViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Group/CommunityInfoViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Call/VoiceCallViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Call/VideoCallViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Call/GroupCallViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Settings/PrivacySettingsViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Settings/ChatBackupViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Chat/GlobalSearchViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Chat/StarredMessagesViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Chat/ForwardPickerViewModel.cs` | Unimplemented |
| `LinkUp/ViewModels/Chat/StickerPickerViewModel.cs` | Unimplemented |

---

## Implementation Order (Priority)
1. Phase 1 — Schema migration (foundation, unblocks everything)
2. Phase 2 — Signal Protocol real E2EE (critical security — currently NO encryption)
3. Phase 3 — Voice notes recording (high-visibility, straightforward fix)
4. Phase 8.1 — Scheduler enhancements (expiry enforcement)
5. Phase 7.1–7.2 — Status compose/viewer
6. Phase 7.3–7.4 — Channel ViewModels
7. Phase 4 — WebRTC/LiveKit calls
8. Phase 5 — Multi-device linking
9. Phase 6 — Encrypted backups
10. Phase 7.5–7.13 — Remaining ViewModels
11. Phase 8.2–8.4 — Backend group calls + contact sync
12. Phase 9 — Security hardening

---

## Phase 1: Prisma Schema Completion

All backend routes use raw SQL against tables not in schema.prisma. Fix this first.

### 1.1 Add missing Prisma models to `schema.prisma`:

```prisma
model Channel {
  id          String   @id @default(uuid())
  ownerId     String
  name        String
  description String?
  avatarUrl   String?
  isPublic    Boolean  @default(true)
  inviteToken String?  @unique
  createdAt   DateTime @default(now())
  owner       User     @relation(fields: [ownerId], references: [id])
  followers   ChannelFollower[]
  posts       ChannelPost[]
  @@map("channels")
}

model ChannelFollower {
  channelId  String
  userId     String
  followedAt DateTime @default(now())
  channel    Channel @relation(fields: [channelId], references: [id])
  user       User    @relation(fields: [userId], references: [id])
  @@id([channelId, userId])
  @@map("channel_followers")
}

model ChannelPost {
  id          String    @id @default(uuid())
  channelId   String
  ciphertext  Bytes
  messageType String
  createdAt   DateTime  @default(now())
  expiresAt   DateTime?
  channel     Channel   @relation(fields: [channelId], references: [id])
  reactions   ChannelPostReaction[]
  @@map("channel_posts")
}

model ChannelPostReaction {
  postId    String
  userId    String
  emoji     String
  createdAt DateTime @default(now())
  post      ChannelPost @relation(fields: [postId], references: [id])
  user      User        @relation(fields: [userId], references: [id])
  @@unique([postId, userId])
  @@map("channel_post_reactions")
}

model Contact {
  ownerId       String
  contactUserId String
  addedAt       DateTime @default(now())
  owner         User @relation("ContactOwner", fields: [ownerId], references: [id])
  contactUser   User @relation("ContactUser", fields: [contactUserId], references: [id])
  @@unique([ownerId, contactUserId])
  @@map("contacts")
}

model BroadcastList {
  id         String   @id @default(uuid())
  ownerId    String
  name       String
  createdAt  DateTime @default(now())
  owner      User     @relation(fields: [ownerId], references: [id])
  recipients BroadcastRecipient[]
  @@map("broadcast_lists")
}

model BroadcastRecipient {
  broadcastId String
  recipientId String
  broadcast   BroadcastList @relation(fields: [broadcastId], references: [id])
  recipient   User          @relation(fields: [recipientId], references: [id])
  @@id([broadcastId, recipientId])
  @@map("broadcast_recipients")
}

model StickerPack {
  id           String   @id @default(uuid())
  name         String
  thumbnailUrl String
  isDefault    Boolean  @default(false)
  stickers     Sticker[]
  userPacks    UserStickerPack[]
  @@map("sticker_packs")
}

model Sticker {
  id      String      @id @default(uuid())
  packId  String
  fileUrl String
  emoji   String
  pack    StickerPack @relation(fields: [packId], references: [id])
  @@map("stickers")
}

model UserStickerPack {
  userId      String
  packId      String
  installedAt DateTime @default(now())
  user        User        @relation(fields: [userId], references: [id])
  pack        StickerPack @relation(fields: [packId], references: [id])
  @@id([userId, packId])
  @@map("user_sticker_packs")
}

model UserBlock {
  blockerId String
  blockedId String
  createdAt DateTime @default(now())
  blocker   User @relation("BlockerUser", fields: [blockerId], references: [id])
  blocked   User @relation("BlockedUser", fields: [blockedId], references: [id])
  @@unique([blockerId, blockedId])
  @@map("user_blocks")
}

model UserReport {
  id         String   @id @default(uuid())
  reporterId String
  reportedId String
  reason     String
  createdAt  DateTime @default(now())
  reporter   User @relation("ReporterUser", fields: [reporterId], references: [id])
  reported   User @relation("ReportedUser", fields: [reportedId], references: [id])
  @@map("user_reports")
}

model OtpCode {
  id           String    @id @default(uuid())
  phone        String
  codeHash     String
  purpose      String    // register | login | change_phone
  attemptCount Int       @default(0)
  lockedUntil  DateTime?
  expiresAt    DateTime
  createdAt    DateTime  @default(now())
  @@map("otp_codes")
}

model ScheduledMessage {
  id          String    @id @default(uuid())
  senderId    String
  recipientId String?
  groupId     String?
  ciphertext  Bytes
  scheduledAt DateTime
  sentAt      DateTime?
  sender      User @relation(fields: [senderId], references: [id])
  @@map("scheduled_messages")
}

model ConversationSettings {
  userId               String
  peerId               String
  isPinned             Boolean  @default(false)
  isArchived           Boolean  @default(false)
  muteUntil            DateTime?
  chatColor            String?
  disappearTimerSeconds Int?
  user                 User @relation(fields: [userId], references: [id])
  @@unique([userId, peerId])
  @@map("conversation_settings")
}

model StatusPost {
  id                String          @id @default(uuid())
  ownerUserId       String
  mediaAttachmentId String?
  caption           String?
  contentType       String          // image | video | text | voice
  createdAt         DateTime        @default(now())
  expiresAt         DateTime
  owner             User            @relation(fields: [ownerUserId], references: [id])
  media             MediaAttachment? @relation(fields: [mediaAttachmentId], references: [id])
  views             StatusView[]
  reactions         StatusReaction[]
  @@map("status_posts")
}

model StatusView {
  postId       String
  viewerUserId String
  viewedAt     DateTime @default(now())
  post         StatusPost @relation(fields: [postId], references: [id])
  viewer       User       @relation(fields: [viewerUserId], references: [id])
  @@id([postId, viewerUserId])
  @@map("status_views")
}

model StatusReaction {
  postId    String
  userId    String
  emoji     String
  createdAt DateTime @default(now())
  post      StatusPost @relation(fields: [postId], references: [id])
  user      User       @relation(fields: [userId], references: [id])
  @@unique([postId, userId])
  @@map("status_reactions")
}

model Community {
  id          String   @id @default(uuid())
  ownerId     String
  name        String
  description String?
  avatarUrl   String?
  inviteToken String?  @unique
  createdAt   DateTime @default(now())
  owner       User     @relation(fields: [ownerId], references: [id])
  members     CommunityMember[]
  groups      CommunityGroup[]
  @@map("communities")
}

model CommunityMember {
  communityId String
  userId      String
  role        String   // admin | member
  joinedAt    DateTime @default(now())
  community   Community @relation(fields: [communityId], references: [id])
  user        User      @relation(fields: [userId], references: [id])
  @@id([communityId, userId])
  @@map("community_members")
}

model CommunityGroup {
  communityId String
  groupId     String
  addedAt     DateTime @default(now())
  community   Community @relation(fields: [communityId], references: [id])
  @@id([communityId, groupId])
  @@map("community_groups")
}

model CallLog {
  id              String   @id @default(uuid())
  callerId        String
  recipientId     String?
  groupId         String?
  kind            String   // audio | video
  state           String   // missed | answered | declined
  durationSeconds Int?
  endedReason     String?
  createdAt       DateTime @default(now())
  caller          User @relation(fields: [callerId], references: [id])
  @@map("call_logs")
}

model LiveLocationShare {
  id              String    @id @default(uuid())
  sharerId        String
  recipientId     String?
  groupId         String?
  lat             Float
  lng             Float
  accuracy        Float?
  durationMinutes Int
  startedAt       DateTime  @default(now())
  expiresAt       DateTime
  endedAt         DateTime?
  sharer          User @relation(fields: [sharerId], references: [id])
  @@map("live_location_shares")
}

model GroupPoll {
  id        String   @id @default(uuid())
  groupId   String
  creatorId String
  question  String
  options   Json
  createdAt DateTime @default(now())
  votes     GroupPollVote[]
  @@map("group_polls")
}

model GroupPollVote {
  pollId      String
  userId      String
  optionIndex Int
  votedAt     DateTime @default(now())
  poll        GroupPoll @relation(fields: [pollId], references: [id])
  user        User      @relation(fields: [userId], references: [id])
  @@unique([pollId, userId])
  @@map("group_poll_votes")
}

model GroupJoinRequest {
  id          String    @id @default(uuid())
  groupId     String
  userId      String
  requestedAt DateTime  @default(now())
  reviewedAt  DateTime?
  reviewerId  String?
  @@map("group_join_requests")
}

model PinnedMessage {
  id        String   @id @default(uuid())
  groupId   String?
  peerId    String?
  messageId String
  pinnedBy  String
  pinnedAt  DateTime @default(now())
  @@map("pinned_messages")
}

model StarredMessage {
  id        String   @id @default(uuid())
  userId    String
  messageId String
  starredAt DateTime @default(now())
  user      User @relation(fields: [userId], references: [id])
  @@unique([userId, messageId])
  @@map("starred_messages")
}

model WsTicket {
  id       String    @id @default(uuid())
  userId   String
  deviceId String
  expiresAt DateTime
  usedAt   DateTime?
  user     User   @relation(fields: [userId], references: [id])
  device   Device @relation(fields: [deviceId], references: [id])
  @@map("ws_tickets")
}

model BackupRecord {
  id            String   @id @default(uuid())
  userId        String
  storageKey    String
  encryptedSize BigInt?
  createdAt     DateTime @default(now())
  user          User @relation(fields: [userId], references: [id])
  @@map("backup_records")
}
```

### 1.2 Update existing models — add missing fields:

**User model additions:**
```prisma
lastSeenAt                   DateTime?
lastSeenVisibility           String    @default("EVERYONE")
profilePhotoVisibility       String    @default("EVERYONE")
aboutVisibility              String    @default("EVERYONE")
statusVisibility             String    @default("CONTACTS")
groupsWhoCanAdd              String    @default("EVERYONE")
about                        String?
readReceiptsEnabled          Boolean   @default(true)
silenceUnknownCallers        Boolean   @default(false)
globalDisappearTimerSeconds  Int?
phoneHash                    String?
deletionRequestedAt          DateTime?
deletedAt                    DateTime?
```

**Group model additions:**
```prisma
description              String?
inviteToken              String?  @unique
requiresApproval         Boolean  @default(false)
sendMessagesRestriction  String   @default("ALL_MEMBERS")
editInfoRestriction      String   @default("ALL_MEMBERS")
```

**Message model additions:**
```prisma
readAt    DateTime?
deletedAt DateTime?
deletedBy String?
expiresAt DateTime?
editedAt  DateTime?
```

### 1.3 Create migration `migrations/003_complete_schema.sql`:
- `CREATE TABLE IF NOT EXISTS` for all 25+ new tables with FKs and indexes
- `ALTER TABLE users ADD COLUMN IF NOT EXISTS` for all new user columns
- `ALTER TABLE groups ADD COLUMN IF NOT EXISTS` for group extras
- `ALTER TABLE messages ADD COLUMN IF NOT EXISTS` for message extras
- Key indexes: `(channel_id, created_at DESC)`, `(owner_user_id)` on status_posts, `(user_id, peer_id)` on conversation_settings

### 1.4 Fix table name inconsistency:
Routes use both `groups` and `groups_tbl`. Add `@@map("groups_tbl")` to Group model OR update all raw SQL queries to use `groups`. Choose one and apply consistently.

---

## Phase 2: Real Signal Protocol E2EE (Frontend — Critical)

Replace placeholder crypto. Use **BouncyCastle.Cryptography** (v2.4.0+, NuGet) — pure C#, no native bindings, cross-platform.

### 2.1 Add to `LinkUp/LinkUp.csproj`:
```xml
<PackageReference Include="BouncyCastle.Cryptography" Version="2.4.0" />
```

### 2.2 Rewrite `SignalProtocolService.cs`:

**Real Curve25519 key generation (replaces P-256 stub):**
```csharp
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

var keyGen = new X25519KeyPairGenerator();
keyGen.Init(new KeyGenerationParameters(new SecureRandom(), 255));
var pair = keyGen.GenerateKeyPair();
var privateKey = ((X25519PrivateKeyParameters)pair.Private).GetEncoded(); // 32 bytes
var publicKey  = ((X25519PublicKeyParameters)pair.Public).GetEncoded();   // 32 bytes
```

**Real Ed25519 signing (replaces HMAC-SHA256 stub):**
```csharp
using Org.BouncyCastle.Crypto.Signers;

var signer = new Ed25519Signer();
signer.Init(true, new Ed25519PrivateKeyParameters(signPrivKeyBytes, 0));
signer.BlockUpdate(data, 0, data.Length);
var signature = signer.GenerateSignature(); // 64 bytes
```

**Real X25519 DH (for X3DH and ratchet):**
```csharp
var agreement = new X25519Agreement();
agreement.Init(new X25519PrivateKeyParameters(myPrivKey, 0));
var sharedSecret = new byte[32];
agreement.CalculateAgreement(new X25519PublicKeyParameters(theirPubKey, 0), sharedSecret, 0);
```

**X3DH Session Establishment (new method `InitiateSessionAsync`):**
```
1. Generate ephemeral key pair EKa (X25519)
2. Fetch recipient's PreKeyBundle from GET /api/devices/:userId/prekey-bundle
   → { identityKey(IKb), signedPreKey(SPKb), signedPreKeySig, oneTimePreKey(OPKb)? }
3. Verify SPKb signature: Ed25519.Verify(IKb, SPKb, signedPreKeySig)
4. DH1 = X25519(IKa_priv,  SPKb_pub)
5. DH2 = X25519(EKa_priv,  IKb_pub)
6. DH3 = X25519(EKa_priv,  SPKb_pub)
7. DH4 = X25519(EKa_priv,  OPKb_pub)  // if OPK available, else omit
8. masterSecret = HKDF-SHA256(DH1 || DH2 || DH3 || DH4, salt=FF*32, info="LinkUp X3DH v1", len=64)
9. rootKey = masterSecret[0..31], chainKey = masterSecret[32..63]
10. Store session: { rootKey, sendChainKey, recvChainKey, ephemeralPubKey, recipientOPKId }
    → in SignalSessionRecord table (SQLCipher)
```

**Double Ratchet Encrypt (new method `RatchetEncrypt`):**
```
1. messageKey = HMAC-SHA256(sendChainKey, 0x01)   // 32 bytes
2. sendChainKey = HMAC-SHA256(sendChainKey, 0x02)  // advance chain, persist
3. iv = SecureRandom(12)
4. ciphertext = AES-256-CBC(messageKey[0..31], iv, PKCS7-padded-plaintext)
5. mac = HMAC-SHA256(messageKey[0..31], iv || ciphertext)
6. envelope = { ephemeralPub(32) || iv(12) || ciphertext || mac(32) }
7. Return base64(envelope)
```

**Double Ratchet Decrypt (new method `RatchetDecrypt`):**
```
1. Parse envelope: ephemeralPub || iv || ciphertext || mac
2. If ephemeralPub != current ratchet key → DH Ratchet step:
   newShared = X25519(myRatchetPriv, ephemeralPub)
   (rootKey, recvChainKey) = KDF(rootKey, newShared)
3. messageKey = HMAC-SHA256(recvChainKey, 0x01)
4. recvChainKey = HMAC-SHA256(recvChainKey, 0x02)
5. Verify: HMAC-SHA256(messageKey[0..31], iv || ciphertext) == mac
6. plaintext = AES-256-CBC-Decrypt(messageKey[0..31], iv, ciphertext)
```

**Sender Keys for Groups (new methods `CreateSenderKeyAsync`, `EncryptGroupMessage`, `DecryptGroupMessage`):**
```
Create:
  senderKeySecret = SecureRandom(32)
  senderChainKey = HKDF(senderKeySecret, "SenderKey", 32)
  Persist { groupId, senderChainKey } in SQLite

Distribute (on group create or member add):
  for each memberDevice:
    Establish X25519 pairwise session (X3DH if new)
    SenderKeyDistributionMsg = { senderKeySecret }
    pairwiseCiphertext = RatchetEncrypt(SenderKeyDistributionMsg)
    POST /api/groups/:id/sender-key { deviceId, distributionMessage: pairwiseCiphertext }

Encrypt group message:
  messageKey = HMAC-SHA256(senderChainKey, 0x01)
  senderChainKey = HMAC-SHA256(senderChainKey, 0x02)  // advance, persist
  iv = SecureRandom(12)
  ciphertext = AES-256-CBC(messageKey, iv, plaintext) + HMAC-SHA256 MAC
  Return single ciphertext (server fans out to all members)

Decrypt group message:
  Look up sender's senderChainKey for group
  Derive messageKey, advance chain
  Verify MAC, decrypt
```

### 2.3 Update `MessagingService.cs`:
- Replace `SimulateSignalEncrypt(plaintext)` → `await _signalService.RatchetEncryptAsync(peerId, plaintext)`
- Replace `SimulateSignalDecrypt(ciphertext)` → `await _signalService.RatchetDecryptAsync(senderId, ciphertext)`
- Add call to `InitiateSessionAsync(peerId)` before first message if no session exists
- On `prekeys:low` WebSocket event → automatically call `POST /api/devices/prekeys/replenish`

### 2.4 Update `GroupChatViewModel.cs`:
- Add `EnsureSenderKeyDistributedAsync()`: check if sender key exists for this group; if not, call `CreateSenderKeyAsync` then distribute
- Call this before first `SendMessageAsync` in a group
- On member removed WebSocket event: rotate sender key (delete old, create new, redistribute)
- Replace plaintext WebSocket send with `_signalService.EncryptGroupMessage(groupId, plaintext)` → send ciphertext

---

## Phase 3: Voice Notes & Audio (Frontend)

### 3.1 `AudioRecorderService.cs` — wire Plugin.Maui.Audio:
```csharp
// In constructor (already DI'd? — if not, use AudioManager.Current):
_audioRecorder = AudioManager.Current.CreateRecorder();

// StartAsync():
var tempPath = Path.Combine(FileSystem.CacheDirectory, $"vnote_{Guid.NewGuid()}.m4a");
await _audioRecorder.StartAsync(tempPath);
_tempFilePath = tempPath;

// StopAsync() → returns (mediaId, mediaKey, durationSeconds):
var result = await _audioRecorder.StopAsync();
var durationSecs = (float)result.Duration.TotalSeconds;
var (mediaId, mediaKey) = await EncryptAndUploadAsync(_tempFilePath);
File.Delete(_tempFilePath); // delete plaintext temp file
return (mediaId, mediaKey, durationSecs);

// EncryptAndUploadAsync():
var (ciphertext, mediaKey) = await _mediaEncryptionService.EncryptAsync(filePath);
var uploadUrl = await _apiClient.PostDataAsync<UploadUrlResponse>("/api/media/upload", ...);
await _httpClient.PutAsync(uploadUrl.Url, new ByteArrayContent(ciphertext));
return (uploadUrl.MediaId, Convert.ToBase64String(mediaKey));
```

### 3.2 `AudioPlayerService.cs` — complete implementation:
```csharp
// PlayAsync(mediaId, mediaKeyBase64):
var downloadUrl = await _apiClient.GetDataAsync<DownloadUrlResponse>($"/api/media/download?key={mediaId}");
var encryptedBytes = await _httpClient.GetByteArrayAsync(downloadUrl.Url);
var plaintext = await _mediaEncryptionService.DecryptAsync(encryptedBytes, Convert.FromBase64String(mediaKeyBase64));
var stream = new MemoryStream(plaintext);
_player = AudioManager.Current.CreatePlayer(stream);
await _player.PlayAsync();

// Expose: Position, Duration, IsPlaying
// Stop/Pause: _player.Stop() / _player.Pause()
```

### 3.3 Wire `ChatViewModel.cs` voice methods:
```csharp
[RelayCommand]
async Task StartVoiceRecordingAsync() {
    var status = await Permissions.RequestAsync<Permissions.Microphone>();
    if (status != PermissionStatus.Granted) return;
    IsRecording = true;
    await _audioRecorderService.StartAsync();
}

[RelayCommand]
async Task StopVoiceRecordingAsync() {
    var (mediaId, mediaKey, duration) = await _audioRecorderService.StopAsync();
    IsRecording = false;
    await _messagingService.SendVoiceNoteAsync(PeerId, mediaId, mediaKey, duration);
}
```

---

## Phase 4: WebRTC / Calls via LiveKit

Backend already has `livekit.service.ts`. Use LiveKit — avoids native WebRTC binding complexity in MAUI.

### 4.1 Backend `call.routes.ts` — add LiveKit token endpoint:
```typescript
router.post('/:callId/livekit-token', authenticate, async (req, res) => {
  const { callId } = req.params;
  const roomName = `call-${callId}`;
  const token = await livekitService.generateToken(roomName, req.user.id);
  res.json({ token, roomName, livekitUrl: process.env.LIVEKIT_URL });
});
```

### 4.2 Frontend `CallService.cs` rewrite:
```csharp
// Replace placeholder SDP with LiveKit flow:

async Task InitiateCallAsync(string peerId, bool isVideo) {
    // 1. Create call record on server + notify peer via WebSocket
    var callResp = await _apiClient.PostDataAsync<CallResponse>("/api/calls", new { recipientId = peerId, kind = isVideo ? "video" : "audio" });
    _currentCallId = callResp.CallId;

    // 2. Get LiveKit token
    var tokenResp = await _apiClient.PostDataAsync<LiveKitTokenResponse>($"/api/calls/{_currentCallId}/livekit-token", null);

    // 3. Connect to LiveKit room (requires LiveKit SDK or manual WebSocket to LiveKit)
    await ConnectToLiveKitRoomAsync(tokenResp.Token, tokenResp.LiveKitUrl, tokenResp.RoomName, isVideo);
    CallState = CallState.Calling;
}

async Task AnswerCallAsync() {
    // Get LiveKit token for this call room
    var tokenResp = await _apiClient.PostDataAsync<LiveKitTokenResponse>($"/api/calls/{_currentCallId}/livekit-token", null);
    await ConnectToLiveKitRoomAsync(tokenResp.Token, tokenResp.LiveKitUrl, tokenResp.RoomName, IsVideoCall);
    CallState = CallState.Connected;
}

async Task EndCallAsync() {
    await _livekitRoom?.DisconnectAsync();
    await _wsService.SendAsync(new { type = "call:end", callId = _currentCallId });
    CallState = CallState.Ended;
}
```

Add NuGet: `LiveKit.Client` SDK (check availability for .NET MAUI) or use `WebRtcSharp` as fallback.

### 4.3 `VoiceCallViewModel.cs`:
- Properties: `CallState`, `IsMuted`, `Duration` (running timer), `RemoteParticipantName`
- `InitiateAsync(peerId)`: call `_callService.InitiateCallAsync(peerId, isVideo: false)`
- `AnswerAsync()`: call `_callService.AnswerCallAsync()`
- `ToggleMuteAsync()`: mute/unmute local audio track
- `EndAsync()`: call `_callService.EndCallAsync()`

### 4.4 `VideoCallViewModel.cs`:
- Extends VoiceCallViewModel + `IsCameraOn`, `LocalVideoSurface`, `RemoteVideoSurface`
- `ToggleCameraAsync()`: enable/disable local video track
- `FlipCameraAsync()`: switch front/back camera

### 4.5 `GroupCallViewModel.cs`:
- Room name: `groupcall-{groupId}-{timestamp}`
- `Participants: ObservableCollection<CallParticipant>`
- Each participant: `DisplayName`, `IsMuted`, `IsVideoOn`, `VideoSurface`
- On participant joined/left: update Participants collection

---

## Phase 5: Multi-Device Support

### 5.1 Backend — add to `device.routes.ts`:
```typescript
// Start linking (primary device generates QR)
router.post('/link/start', authenticate, async (req, res) => {
  const linkingSecret = crypto.randomBytes(128);
  await redis.setEx(`link:${req.user.id}`, 300, linkingSecret.toString('base64')); // 5 min TTL
  const qrPayload = Buffer.concat([
    linkingSecret,
    Buffer.from(req.user.id) // userId so companion knows who to link to
  ]);
  res.json({ qrPayload: qrPayload.toString('base64') });
});

// Complete linking (companion device scans QR)
router.post('/link/complete', async (req, res) => {
  const { userId, linkingSecret, identityKey, signedPreKey, signedPreKeySignature, oneTimePreKeys, deviceLabel, platform, pushToken } = req.body;
  const stored = await redis.get(`link:${userId}`);
  if (!stored || stored !== linkingSecret) return res.status(401).json({ error: 'Invalid or expired linking token' });
  await redis.del(`link:${userId}`);
  // Register companion device (same as POST /api/devices/register)
  const device = await deviceService.registerDevice({ userId, identityKey, signedPreKey, ... });
  const tokens = await authService.issueTokens(userId, device.id);
  res.json({ deviceId: device.id, ...tokens });
});

// List devices
router.get('/', authenticate, async (req, res) => {
  const devices = await pool.query(
    `SELECT id, device_label, platform, last_active_at, created_at FROM devices WHERE user_id = $1 ORDER BY created_at`,
    [req.user.id]
  );
  res.json({ devices: devices.rows.map(d => ({ ...d, isCurrentDevice: d.id === req.device.id })) });
});

// Revoke device
router.delete('/:id', authenticate, async (req, res) => {
  // Verify device belongs to user
  const device = await pool.query(`SELECT * FROM devices WHERE id = $1 AND user_id = $2`, [req.params.id, req.user.id]);
  if (!device.rows[0]) return res.status(404).json({ error: 'Device not found' });
  await pool.query(`DELETE FROM devices WHERE id = $1`, [req.params.id]);
  await pool.query(`DELETE FROM one_time_pre_keys WHERE device_id = $1`, [req.params.id]);
  await pool.query(`DELETE FROM refresh_tokens WHERE device_id = $1`, [req.params.id]);
  // Send force-logout push to that device's push token
  await pushService.sendForceLinkRevocation(device.rows[0].push_token, device.rows[0].push_platform);
  res.status(204).send();
});
```

### 5.2 Frontend `LinkedDevicesPage.xaml.cs`:
```csharp
// Load devices: GET /api/devices → populate ListView
// Link device button:
//   1. GET /api/devices/link/start → qrPayload
//   2. Display QR code (ZXingNet.Maui QR generator) in modal sheet
//   3. Poll GET /api/devices every 5s to detect new device
// Revoke: long-press → confirm alert → DELETE /api/devices/:id → reload list
```

Add NuGet: `ZXing.Net.Maui` for QR code rendering.

---

## Phase 6: Encrypted Backups

### 6.1 Backend — new file `src/routes/backup.routes.ts`:
```typescript
router.post('/init', authenticate, async (req, res) => {
  const { keyHash } = req.body; // sha256(userKey) — never store the key itself
  const backup = await pool.query(
    `INSERT INTO backup_records (user_id, storage_key, key_hash) VALUES ($1, $2, $3) RETURNING id`,
    [req.user.id, `backups/${req.user.id}/${Date.now()}.enc`, keyHash]
  );
  res.json({ backupId: backup.rows[0].id });
});

router.post('/upload', authenticate, async (req, res) => {
  const { backupId } = req.body;
  const record = await pool.query(`SELECT storage_key FROM backup_records WHERE id = $1 AND user_id = $2`, [backupId, req.user.id]);
  const uploadUrl = await mediaService.getUploadUrl(record.rows[0].storage_key, 'application/octet-stream');
  res.json({ uploadUrl });
});

router.post('/complete', authenticate, async (req, res) => {
  const { backupId, encryptedSize } = req.body;
  await pool.query(`UPDATE backup_records SET encrypted_size = $1 WHERE id = $2 AND user_id = $3`, [encryptedSize, backupId, req.user.id]);
  res.status(204).send();
});

router.get('/info', authenticate, async (req, res) => {
  const record = await pool.query(
    `SELECT created_at, encrypted_size FROM backup_records WHERE user_id = $1 ORDER BY created_at DESC LIMIT 1`,
    [req.user.id]
  );
  res.json(record.rows[0] ?? null);
});

router.get('/download', authenticate, async (req, res) => {
  const record = await pool.query(
    `SELECT storage_key FROM backup_records WHERE user_id = $1 ORDER BY created_at DESC LIMIT 1`,
    [req.user.id]
  );
  if (!record.rows[0]) return res.status(404).json({ error: 'No backup found' });
  const downloadUrl = await mediaService.getDownloadUrl(record.rows[0].storage_key);
  res.json({ downloadUrl });
});
```

Register in `index.ts`: `import backupRouter from './routes/backup.routes'; app.use('/api/backup', backupRouter);`

### 6.2 Frontend `ChatBackupViewModel.cs`:
```csharp
// Backup:
[RelayCommand]
async Task BackupNowAsync() {
    // 1. Get or generate 32-byte backup key (stored in SecureStorage)
    var backupKey = await GetOrCreateBackupKeyAsync();

    // 2. Read local SQLite DB bytes
    var dbPath = LocalDatabase.DbPath;
    var dbBytes = await File.ReadAllBytesAsync(dbPath);

    // 3. Encrypt: AES-256-GCM
    var iv = RandomNumberGenerator.GetBytes(12);
    using var aes = new AesGcm(backupKey);
    var tag = new byte[16];
    var ciphertext = new byte[dbBytes.Length];
    aes.Encrypt(iv, dbBytes, ciphertext, tag);
    var blob = Concat(iv, ciphertext, tag); // iv(12) + ciphertext + tag(16)

    // 4. Upload to server
    var init = await _apiClient.PostDataAsync<BackupInitResponse>("/api/backup/init", new { keyHash = SHA256(backupKey) });
    var upload = await _apiClient.PostDataAsync<UploadResponse>("/api/backup/upload", new { backupId = init.BackupId });
    await _httpClient.PutAsync(upload.UploadUrl, new ByteArrayContent(blob));
    await _apiClient.PostVoidAsync("/api/backup/complete", new { backupId = init.BackupId, encryptedSize = blob.Length });

    LastBackupDate = DateTime.UtcNow;
}

// Restore:
[RelayCommand]
async Task RestoreFromBackupAsync() {
    var backupKey = await PromptForBackupKeyAsync();
    var download = await _apiClient.GetDataAsync<DownloadResponse>("/api/backup/download");
    var blob = await _httpClient.GetByteArrayAsync(download.DownloadUrl);
    // Decrypt AES-256-GCM
    var iv = blob[..12]; var ciphertext = blob[12..^16]; var tag = blob[^16..];
    using var aes = new AesGcm(backupKey);
    var plaintext = new byte[ciphertext.Length];
    aes.Decrypt(iv, ciphertext, tag, plaintext);
    // Overwrite local DB
    await File.WriteAllBytesAsync(LocalDatabase.DbPath, plaintext);
    await Application.Current.MainPage.DisplayAlert("Restored", "Restart the app to use restored data.", "OK");
}
```

---

## Phase 7: Missing ViewModel Implementations

### 7.1 `StatusComposeViewModel.cs`:
```csharp
// PickMediaAsync() → MediaPicker.PickPhotoAsync() / PickVideoAsync()
// CaptureFromCameraAsync() → MediaPicker.CapturePhotoAsync()
// PostAsync():
//   1. Encrypt media via MediaEncryptionService
//   2. Upload to R2 via /api/media/upload
//   3. POST /api/status { mediaId, mediaKey(in caption), caption, contentType, expiresAt = Now+24h }
// TextStatusAsync() → POST /api/status { contentType: "text", caption, backgroundColor }
// AudiencePickerOptions: ["My Contacts", "My Contacts Except...", "Only Share With..."]
```

### 7.2 `StatusViewerViewModel.cs`:
```csharp
// Properties: CurrentStatus, AllStatuses (for swipe), Progress (timer 0..1), ViewCount
// LoadAsync(ownerId):
//   GET /api/status/feed → filter to ownerId's statuses, download media (decrypt)
// Auto-timer: 5s per status → advance to next, POST /api/status/:id/view
// SwipeLeftCommand → NextStatus(), SwipeRightCommand → PreviousStatus()
// ReactAsync(emoji) → POST /api/status/:id/react
// ReplyAsync() → navigate to ChatPage with statusReference
```

### 7.3 `ChannelViewModel.cs` (complete partial):
```csharp
// LoadPostsAsync() → GET /api/channels/:id/posts → decrypt + display
// LoadMoreAsync() → cursor pagination (before param)
// ReactAsync(postId, emoji) → POST /api/channels/:id/posts/:postId/react
// FollowToggleAsync() → POST/DELETE /api/channels/:id/follow, update IsFollowing
// SharePostAsync() → ForwardPicker with channel post reference
```

### 7.4 `ChannelListViewModel.cs`:
```csharp
// FollowingChannels → GET /api/channels?type=following
// DiscoverChannels → GET /api/channels?type=discover
// SearchAsync(q) → GET /api/search/channels?q=
// NavigateToChannelAsync(channelId) → push ChannelPage
```

### 7.5 `CommunityListViewModel.cs`:
```csharp
// Communities → GET /api/communities
// CreateCommunityAsync() → push CreateCommunityPage
// NavigateToCommunityAsync(communityId) → push CommunityInfoPage
```

### 7.6 `CommunityInfoViewModel.cs`:
```csharp
// LoadAsync(communityId) → GET /api/communities/:id → Community + Groups + Members
// AddGroupAsync() → alert picker with user's groups → POST /api/communities/:id/groups
// NavigateToGroupAsync(groupId) → push GroupChatPage
// InviteAsync() → copy invite link or share
```

### 7.7 `PrivacySettingsViewModel.cs`:
```csharp
// LoadAsync() → GET /api/users/me → map to UI options
// Pickers: LastSeenVisibility (Everyone/Contacts/Nobody), ProfilePhotoVisibility, etc.
// Toggles: ReadReceiptsEnabled, SilenceUnknownCallers
// SaveAsync() → PUT /api/users/me/privacy { ... }
```

### 7.8 `DisappearingMessagesViewModel.cs`:
```csharp
// Load global timer from /api/users/me
// Options: Off (0), 24h (86400), 7 days (604800), 90 days (7776000)
// SaveAsync() → PUT /api/users/me/privacy { globalDisappearTimerSeconds }
```

### 7.9 `GlobalSearchViewModel.cs`:
```csharp
// SearchAsync(query):
//   var contacts = GET /api/search/contacts?q=
//   var groups   = GET /api/search/groups?q=
//   var channels = GET /api/search/channels?q=
//   Display in 3 sections
// NavigateToResult(result) → chat/group/channel accordingly
```

### 7.10 `StarredMessagesViewModel.cs`:
```csharp
// LoadAsync() → GET /api/messages/starred
// NavigateToMessageAsync(msg) → open chat and scroll to message
// UnstarAsync(messageId) → DELETE /api/messages/:id/star
```

### 7.11 `ForwardPickerViewModel.cs`:
```csharp
// Contacts: GET /api/search/contacts?q= (with empty q = all)
// Groups: GET /api/groups
// MultiSelect: up to 5 targets
// ConfirmForwardAsync():
//   for each target: MessagingService.ForwardMessageAsync(messageId, target)
//   show toast "Forwarded to N chats"
```

### 7.12 `StickerPickerViewModel.cs`:
```csharp
// MyPacks: GET /api/stickers/my-packs
// AllPacks (browse): GET /api/stickers/packs
// InstallAsync(packId): POST /api/stickers/packs/:id/install → reload MyPacks
// SendStickerAsync(sticker):
//   _messagingService.SendStickerAsync(PeerId, sticker.FileUrl, sticker.Emoji)
```

### 7.13 `AccountInfoViewModel.cs` / `YouViewModel.cs`:
```csharp
// Load: GET /api/users/me
// Edit displayName → PUT /api/users/me { displayName }
// Edit avatar → pick photo → upload → PUT /api/users/me { avatarUrl }
// Edit about → PUT /api/users/me/about { about }
// Change phone → navigate ChangePhonePage
// QR code → navigate QrCodeProfilePage
// Delete account → confirm → DELETE /api/users/me
```

---

## Phase 8: Backend Enhancements

### 8.1 Scheduler additions (`scheduler.service.ts`):
```typescript
// Add to the 30-second interval:

// Expire messages with disappear timers
await pool.query(`DELETE FROM messages WHERE expires_at IS NOT NULL AND expires_at < NOW()`);

// Expire status posts
const expiredStatuses = await pool.query(`DELETE FROM status_posts WHERE expires_at < NOW() RETURNING media_attachment_id`);
// Delete orphaned media attachments from R2
for (const row of expiredStatuses.rows) {
  if (row.media_attachment_id) {
    const att = await pool.query(`SELECT storage_key FROM media_attachments WHERE id = $1`, [row.media_attachment_id]);
    if (att.rows[0]) await s3Client.send(new DeleteObjectCommand({ Bucket: R2_BUCKET, Key: att.rows[0].storage_key }));
    await pool.query(`DELETE FROM media_attachments WHERE id = $1`, [row.media_attachment_id]);
  }
}

// Expire media attachments with TTL
const expiredMedia = await pool.query(`SELECT storage_key FROM media_attachments WHERE ttl_expires_at IS NOT NULL AND ttl_expires_at < NOW()`);
for (const row of expiredMedia.rows) {
  await s3Client.send(new DeleteObjectCommand({ Bucket: R2_BUCKET, Key: row.storage_key }));
}
await pool.query(`DELETE FROM media_attachments WHERE ttl_expires_at IS NOT NULL AND ttl_expires_at < NOW()`);

// Mark live location shares as ended
await pool.query(`UPDATE live_location_shares SET ended_at = NOW() WHERE expires_at < NOW() AND ended_at IS NULL`);
```

### 8.2 Group calls (`groupcall.routes.ts`):
```typescript
router.post('/', authenticate, async (req, res) => {
  const { groupId, kind } = req.body;
  // Verify user is member of group
  // Create call log entry
  const call = await pool.query(
    `INSERT INTO call_logs (caller_id, group_id, kind, state) VALUES ($1, $2, $3, 'ringing') RETURNING id`,
    [req.user.id, groupId, kind]
  );
  const callId = call.rows[0].id;
  const roomName = `groupcall-${groupId}-${callId}`;
  const token = await livekitService.generateToken(roomName, req.user.id);

  // Get online group members, notify them
  const members = await pool.query(`SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`, [groupId]);
  for (const { user_id } of members.rows) {
    if (user_id !== req.user.id) {
      sendToUser(user_id, { type: 'call:incoming', callId, callerId: req.user.id, groupId, kind, roomName });
    }
  }
  res.json({ callId, token, roomName, livekitUrl: process.env.LIVEKIT_URL });
});

router.post('/:id/join', authenticate, async (req, res) => {
  const call = await pool.query(`SELECT group_id FROM call_logs WHERE id = $1`, [req.params.id]);
  const roomName = `groupcall-${call.rows[0].group_id}-${req.params.id}`;
  const token = await livekitService.generateToken(roomName, req.user.id);
  res.json({ token, roomName, livekitUrl: process.env.LIVEKIT_URL });
});
```

### 8.3 Contact sync (add to `user.routes.ts`):
```typescript
router.post('/contacts/sync', authenticate, async (req, res) => {
  const { phoneHashes } = req.body; // string[]
  const matches = await pool.query(
    `SELECT id, display_name, phone_hash FROM users WHERE phone_hash = ANY($1::text[]) AND deleted_at IS NULL`,
    [phoneHashes]
  );
  // Store matched contacts
  for (const match of matches.rows) {
    await pool.query(
      `INSERT INTO contacts (owner_id, contact_user_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.user.id, match.id]
    );
  }
  res.json({ contacts: matches.rows.map(r => ({ userId: r.id, displayName: r.display_name, phoneHash: r.phone_hash })) });
});
```

---

## Phase 9: Security Hardening

### 9.1 Certificate pinning (Android) — `Platforms/Android/Resources/xml/network_security_config.xml`:
```xml
<?xml version="1.0" encoding="utf-8"?>
<network-security-config>
  <domain-config cleartextTrafficPermitted="false">
    <domain includeSubdomains="true">clloxy-production.up.railway.app</domain>
    <pin-set expiration="2027-01-01">
      <!-- Replace with actual SHA-256 of server cert public key -->
      <pin digest="SHA-256">REPLACE_WITH_ACTUAL_CERT_HASH=</pin>
    </pin-set>
  </domain-config>
</network-security-config>
```

### 9.2 Backend rate limit additions in `middleware/rateLimiter.ts`:
```typescript
export const deviceLinkRateLimiter = rateLimit({ windowMs: 60*60*1000, max: 5 }); // 5/hour
export const backupRateLimiter = rateLimit({ windowMs: 60*60*1000, max: 10 });     // 10/hour
// Apply in device.routes.ts and backup.routes.ts
```

### 9.3 Fix groups table name inconsistency:
In `schema.prisma`, add `@@map("groups")` to Group model (or `@@map("groups_tbl")` and update all raw SQL). Pick one and apply globally. Recommended: keep `groups` and update raw SQL queries that reference `groups_tbl`.

---

## Verification

### Backend:
```bash
cd D:\sumit14\sem_4\my_apps\linkup-backend

# Apply Phase 1 schema
psql $DATABASE_URL -f migrations/003_complete_schema.sql
npx prisma generate

# Start and test
npm run dev
curl http://localhost:3000/health  # should return { status: "ok" }

# Test via wscat:
wscat -c "ws://localhost:3000/ws?ticket=<ticket>"
# Send: {"type":"message:send","recipientId":"...","ciphertext":"<base64>","clientMessageId":"uuid"}
# Expect: {"type":"message:deliver","..."}  on recipient socket
```

### Frontend:
```bash
dotnet build D:\sumit14\sem_4\my_apps\LinkUp\LinkUp.csproj
# Should compile with 0 errors after BouncyCastle + ZXing.Net.Maui added
```

**End-to-end tests on Android emulator:**

| Test | Expected result |
|------|----------------|
| Register 2 users (OTP flow) | Devices registered, 100 OTKs uploaded |
| User A sends message to B | B receives ciphertext; A can decrypt B's reply — no plaintext in server logs |
| Intercept WebSocket with mitmproxy | All `ciphertext` fields are opaque base64, not readable text |
| Voice note: record 5s, send, receive | B plays back correct audio without error |
| Create group, send message | All members receive and can decrypt; server log shows opaque ciphertext |
| Status create + view | Photo status visible to contacts for 24h; view count increments |
| Call initiate (voice) | LiveKit room created; both sides hear audio |
| Revoke linked device | Device removed from list; that device can no longer receive messages |
| Set 24h disappear timer | Message deleted from both clients after 24h; scheduler confirms deletion |
| Backup + restore | Restore DB on fresh install, messages reappear |
| SQLCipher verification | Open DB file with wrong key in DB Browser → fails |
| R2 bucket inspection | Media objects are binary blobs, not readable without mediaKey |

### Security Checklist:
- [ ] No plaintext message content in server logs (Pino redacts `ciphertext` — verify it's in redact list)
- [ ] Server-side `ciphertext` column contains bytes, not UTF-8 readable text
- [ ] Private keys never leave SecureStorage (Keychain/Keystore)
- [ ] Safety number on both devices matches after session establishment
- [ ] OTKs consumed (count decreases after each new session) and auto-replenished at < 10
- [ ] Token rotation: using old refresh token after rotation returns 401 and logs out all devices
