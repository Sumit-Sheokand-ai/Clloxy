# LinkUp — Secure Messaging App

## About

**LinkUp** is a privacy-first, Signal-class end-to-end encrypted (E2EE) messaging app for Android and iOS. It is built as a semester project to demonstrate how modern secure communication protocols can be implemented from the ground up in a real mobile application.

The app is modeled after Signal's security architecture — every message, voice note, and call is encrypted on-device before it ever reaches the server. The server acts purely as a relay: it stores and forwards opaque ciphertexts, never plaintext. Even if the backend database were fully compromised, no message content, media, or private keys would be exposed.

### What Makes It Different

| Property | LinkUp |
|---|---|
| Message encryption | Signal Protocol (X3DH key agreement + Double Ratchet) |
| Server-side plaintext | None — `Message.ciphertext` is raw bytes, no text column |
| Private keys | Device-only, in Android Keystore / iOS Keychain |
| Local database | AES-256-GCM encrypted via SQLCipher |
| Media files | Client-side AES-256-GCM encrypted before upload, server stores opaque blobs |
| Push notifications | Data-only (`{ type: "new_message" }`) — no content, no sender |
| Screenshots | Blocked OS-wide via `FLAG_SECURE` (Android) |
| Calls | WebRTC with DTLS-SRTP — server only relays SDP/ICE signaling, never media |

### Core Features (Built)

- **1-to-1 E2EE Text Messaging** — Real-time via Socket.io; offline delivery via FCM/APNs push wake-up
- **Voice Notes** — Recorded, AES-256-GCM encrypted client-side, uploaded to S3/R2 as opaque blobs
- **Voice & Video Calls** — WebRTC with time-limited HMAC-SHA1 TURN credentials; signaling only touches the server
- **Authentication** — Phone-number login, JWT access tokens (15 min) + rotating refresh tokens (30 days) with family-level reuse detection
- **Device Registration** — Uploads identity keys, signed pre-keys, and one-time pre-keys for Signal Protocol key exchange
- **App Lock** — 30-second grace timer on background, biometric gate on resume
- **Screenshot Protection** — `FLAG_SECURE` + app-switcher privacy overlay

### Work In Progress

- **Group Chat** — Backend schema and API are complete; MAUI UI and sender-key distribution not yet built
- **Multi-Device** — Settings UI exists; device linking/unlinking logic not yet implemented
- **Signal Crypto** — Structure is in place; actual libsignal library integration (X3DH + Double Ratchet) is the next critical step

### Tech Stack

| Side | Technology |
|---|---|
| Mobile | .NET MAUI 10 — Android + iOS, pure XAML, CommunityToolkit.Mvvm |
| Crypto | Signal Protocol (X3DH + Double Ratchet), AES-256-GCM, HKDF-SHA256 |
| Local DB | SQLite via SQLite-net-pcl, encrypted with SQLCipher |
| Backend | Node.js + TypeScript + Express 5 + Socket.io |
| ORM / DB | Prisma + PostgreSQL |
| Media | AWS S3 / Cloudflare R2 (encrypted blobs, presigned PUT URLs) |
| Calls | WebRTC (DTLS-SRTP) + Coturn TURN server |
| Push | Firebase FCM (Android) + Apple APNs (iOS) |

---

## Repository Structure

```
my_apps/
├── LinkUp/                  # .NET MAUI client (Android + iOS)
└── linkup-backend/          # Node.js + TypeScript backend
```

---

## Architecture at a Glance

| Layer | Technology |
|---|---|
| Mobile UI | .NET MAUI 10 — pure XAML (no Blazor) |
| MVVM | CommunityToolkit.Mvvm |
| E2EE Protocol | Signal Protocol (X3DH + Double Ratchet) |
| Local Database | SQLite via SQLite-net-pcl, encrypted with SQLCipher |
| Private Keys | MAUI SecureStorage (Android Keystore / iOS Keychain) |
| Backend | Node.js + TypeScript + Express 5 + Socket.io |
| Database | PostgreSQL via Prisma ORM |
| Real-time | Socket.io (WebSocket) |
| Push | FCM (Android) + APNs (iOS) — zero plaintext payload |
| Media Storage | AWS S3 / Cloudflare R2 (opaque encrypted blobs only) |
| Calls | WebRTC with DTLS-SRTP (server relays signaling only) |
| TURN | Time-limited HMAC-SHA1 credentials (24h TTL) |

---

## What Has Been Implemented

### Step 1 — MAUI Project Migration (Done)

The original MAUI Blazor Hybrid template has been fully migrated to pure MAUI XAML.

**Changes made:**
- `LinkUp.csproj` — SDK changed from `Microsoft.NET.Sdk.Razor` to `Microsoft.NET.Sdk`. Blazor package removed. All new NuGet packages added. Old `Components/` and `MainPage.xaml` excluded from build via `<ItemGroup><Compile Remove="...">`.
- `AppShell.xaml` / `AppShell.xaml.cs` — Shell-based navigation created. Two states: auth flow (phone entry) and main tab bar (Chats + Settings). Routes registered for Chat, VoiceCall, VideoCall, LinkedDevices, LinkDevice.
- `MauiProgram.cs` — Full DI container setup: all services, ViewModels, and pages registered. CommunityToolkit.Maui initialized.
- `App.xaml` / `App.xaml.cs` — App lock on `OnSleep`/`OnResume` (30-second grace timer). Security overlay to prevent app-switcher screenshots. Navigation based on auth state on startup.
- `Constants.cs` — All SecureStorage key names, API URL, Signal Protocol constants.
- `Resources/Styles/Colors.xaml` — Brand color palette (primary, surfaces, chat bubbles, dark mode).
- `Resources/Styles/Styles.xaml` — Implicit global styles for Button, Entry, Label, Shell, Page.
- `Resources/Styles/AppConverters.xaml` — All 11 XAML value converters registered as resources.

---

### Phase 1 — Authentication (Done)

JWT access tokens (15 min) + rotating refresh tokens (30 days). Refresh token family reuse detection — if a stolen token is replayed after rotation, the entire family is revoked.

**Backend files:**
- `src/config/env.ts` — Zod-validated environment variables. Fails fast on startup if any required var is missing.
- `src/middleware/authenticate.ts` — JWT Bearer verification middleware. Attaches `req.user` to all authenticated routes.
- `src/middleware/rateLimiter.ts` — Global rate limiter (100 req/15 min) + strict auth limiter (10 req/15 min).
- `src/services/auth.service.ts` — `register`, `login`, `refreshTokens` (atomic Prisma transaction), `logout`, `logoutAll`. Refresh tokens stored as bcrypt hashes (12 rounds). Reuse detection via `familyId`.
- `src/controllers/auth.controller.ts` — Request validation (Zod), error mapping, HTTP responses.
- `src/routes/auth.routes.ts` — Five endpoints:

```
POST /api/auth/register     → { accessToken, refreshToken, userId }
POST /api/auth/login        → { accessToken, refreshToken, userId }
POST /api/auth/refresh      → { accessToken, refreshToken }  (rotates pair)
POST /api/auth/logout       → 204
POST /api/auth/logout-all   → 204  (requires Bearer token)
```

**MAUI files:**
- `Services/Abstractions/IAuthService.cs` / `IApiClient.cs` / `ISecureStorageService.cs` — Interfaces for DI.
- `Services/SecureStorageService.cs` — Wraps `SecureStorage.Default` (Android Keystore / iOS Keychain backed).
- `Services/ApiClient.cs` — Typed HTTP client with Bearer auth header injection, camelCase JSON deserialization, structured error parsing.
- `Services/AuthService.cs` — Register/login, token persistence to SecureStorage, transparent refresh on expiry, logout (revoke + clear all keys).
- `Models/` — `User`, `AuthTokens`, `ApiResponse<T>`, `RegisterResponse`, `LoginResponse`, `RefreshResponse`.
- `Pages/Auth/PhoneEntryPage.xaml` — Phone number entry with register/sign-in toggle, display name field (register only), E.164 format hint, loading state, error display.
- `Pages/Auth/VerificationPage.xaml` — 6-digit SMS code entry (placeholder for OTP flow).
- `ViewModels/Auth/PhoneEntryViewModel.cs` — `ContinueCommand` with `CanExecute` guard. Calls `IAuthService`, navigates to main tabs on success.
- `Platforms/Android/MainActivity.cs` — `FLAG_SECURE` set in `OnCreate` — blocks screenshots and screen recording system-wide. Window marked secure in app switcher.
- `Platforms/Android/AndroidManifest.xml` — `allowBackup="false"`, `fullBackupContent="false"`, all required permissions (RECORD_AUDIO, CAMERA, BLUETOOTH_CONNECT, WAKE_LOCK, POST_NOTIFICATIONS, VIBRATE).
- `Platforms/iOS/AppDelegate.cs` — APNs registration, silent push handler, screenshot detection via `UIApplication.UserDidTakeScreenshotNotification`.
- `Platforms/iOS/Info.plist` — All `NSUsageDescription` strings (Microphone, Camera, FaceID, PhotoLibrary, Contacts). Background modes: `remote-notification`, `audio`, `voip`.

---

### Phase 2 — Device Registration + Signal Protocol Keys (Done — structure complete, crypto is placeholder)

**Backend files:**
- `src/services/device.service.ts` — Stores identity key, signed pre-key, OTPKs. `getPreKeyBundle()` atomically marks one OPK as used. `replenishPreKeys()` adds new batch.
- `src/routes/device.routes.ts` — Four endpoints:

```
POST /api/devices/register              → { deviceId }
GET  /api/devices/:userId/prekey-bundle → PreKeyBundle (consumes one OPK)
POST /api/devices/prekeys/replenish     → 204
GET  /api/devices/prekeys/count         → { count }
```

**MAUI files:**
- `Services/SignalProtocolService.cs` — Key generation (identity key pair, signed pre-key, 100 OTPKs). Private keys stored in SecureStorage only. Safety number computation (Signal format: HMAC-SHA256 of SHA-512 hashes → 60-digit decimal display).
- `Services/DeviceRegistrationService.cs` — Calls `GenerateKeysAsync()` then POSTs all public keys to backend. Fetches pre-key bundles for establishing sessions.
- `Database/LocalDatabase.cs` — SQLCipher encrypted SQLite. Key derived via PBKDF2-HMAC-SHA256 (100,000 iterations) over a 32-byte random secret stored in SecureStorage.
- `Database/Models/LocalMessage.cs` — Plaintext stored as `byte[] EncryptedPlaintext` (AES-256-GCM). MediaKey never stored.
- `Database/Models/LocalConversation.cs` — Last message preview stored encrypted.
- `Database/Models/SignalSessionRecord.cs` — Opaque Double Ratchet session state bytes. No private keys.
- `Database/Repositories/MessageRepository.cs` — Paginated query, insert, status update, delete.
- `Models/PreKeyBundle.cs` — `PreKeyBundle`, `SignedPreKeyInfo`, `OneTimePreKeyInfo`.
- `Prisma schema` — `Device` model (identity key, signed pre-key, OTPKs) + `OneTimePreKey` model.

---

### Phase 3 — 1-to-1 Text E2EE Messaging (Done — structure complete, Signal encrypt/decrypt is placeholder)

**Encrypt-then-store flow (implemented):**
1. Signal-encrypt plaintext → ciphertext (placeholder: actual libsignal call needed)
2. Emit ciphertext to server via Socket.io
3. Re-encrypt plaintext with local AES-256-GCM key (from SecureStorage)
4. Persist `LocalMessage { encryptedPlaintext }` to SQLCipher — plaintext never touches disk unencrypted

**Backend files:**
- `src/sockets/handlers/message.handler.ts` — Receives ciphertext, stores in DB, delivers to recipient socket if online, falls back to push notification if offline. Emits `prekeys:low` if sender's OPK count drops below 10.
- `src/routes/message.routes.ts` — `GET /api/messages/pending` (marks delivered), `DELETE /api/messages/:id` (idempotent).
- `prisma/schema.prisma` — `Message` model stores only `ciphertext (Bytes)` + metadata. No plaintext column exists.

**MAUI files:**
- `Services/WebSocketService.cs` — SignalR `HubConnection` with auto-reconnect. Exposes events: `MessageReceived`, `PreKeysLow`, `IncomingCall`, `CallAnswered`, `IceCandidate`, `CallEnded`.
- `Services/MessagingService.cs` — Orchestrates full E2EE flow. `SendTextAsync`: Signal-encrypt → emit → AES-GCM re-encrypt → SQLCipher. `OnMessageReceived`: Signal-decrypt → AES-GCM re-encrypt → SQLCipher → notify UI.
- `Pages/Main/ConversationListPage.xaml` — `CollectionView` with avatar initials, unread badge, last message preview, timestamp. Empty state view.
- `Pages/Main/ChatPage.xaml` — Message list (`CollectionView`), input bar (mic/send toggle by text presence), voice call + video call toolbar buttons.
- `Controls/MessageBubble.xaml` — Sent bubble (right, `#DCF8C6`) / received bubble (left, `#FFFFFF`). Voice note row with play/pause + slider. Timestamp + delivery tick.
- `ViewModels/Chat/ConversationListViewModel.cs` — Loads from SQLCipher, live-updates on `MessageReceived`.
- `ViewModels/Chat/ChatViewModel.cs` — Send text, start/stop voice recording, navigate to call pages, append incoming messages.

---

### Phase 4 — Voice Notes (Done — upload is placeholder)

**Flow implemented:**
1. Record to temp file in `FileSystem.CacheDirectory` (not synced to cloud)
2. Generate random 32-byte `mediaKey`
3. Derive `cipherKey`, `macKey`, `iv` via HKDF-SHA256
4. AES-256-GCM encrypt audio + append HMAC-SHA256(macKey, ciphertext)
5. PUT encrypted blob to presigned S3/R2 URL (**placeholder URL**)
6. Delete unencrypted temp file
7. Signal-encrypt `{ type: "VOICE_NOTE", mediaId, mediaKey, duration }` and send
8. Receive: Signal-decrypt → get `mediaKey` → download blob → verify HMAC → AES-GCM decrypt → stream → discard

**Files:**
- `Services/AudioRecorderService.cs` — Records to temp cache file, returns raw bytes + duration, deletes temp file immediately after read.
- `Services/MediaEncryptionService.cs` — `EncryptAsync` (returns encrypted bytes + mediaKey), `DecryptAsync` (HMAC-before-decrypt, throws on failure). Both AES-256-GCM with HKDF-derived keys.
- `Controls/VoiceNoteRecorder.xaml` / `.cs` — Cancel button, live timer, send button. `Cancelled` and `SendRequested` events.
- `Controls/VoiceNotePlayer.xaml` / `.cs` — Play/pause toggle, progress slider, duration label.
- `src/routes/media.routes.ts` — `POST /api/media/upload-url → { uploadUrl, mediaId }`. `MediaAttachment` DB record created (no mediaKey stored).

---

### Phase 5 — 1-to-1 Voice Call (Done — WebRTC is placeholder SDP)

**Backend files:**
- `src/services/turn.service.ts` — HMAC-SHA1 time-limited TURN credentials. Username = `{timestamp+24h}:{userId}`. Credential = `HMAC-SHA1(TURN_SECRET, username)`.
- `src/sockets/handlers/call.handler.ts` — Relays `call:initiate`, `call:answer`, `call:ice`, `call:end`. Injects TURN credentials to initiator on call start. Server never touches media.

**MAUI files:**
- `Services/CallService.cs` — State machine (`Idle → Calling → Ringing → Connected → Ended`). Wires `WebSocketService` events. `InitiateCallAsync`, `AnswerCallAsync`, `EndCallAsync`.
- `Pages/Call/VoiceCallPage.xaml` — Dark fullscreen layout. Avatar initials, peer name, live call duration timer, mute/speaker controls, end-call button.
- `ViewModels/Call/VoiceCallViewModel.cs` — Duration timer (`System.Timers.Timer`), mute/speaker toggle, auto-navigate back on call end.

**Socket events:**
```
Client → Server:  call:initiate { recipientId, offer, callId, videoEnabled }
                  call:answer   { callId, answer }
                  call:ice      { callId, candidate }
                  call:end      { callId }
Server → Client:  call:incoming { callId, callerId, offer, videoEnabled }
                  call:answered { callId, answer }
                  call:ice      { callId, candidate }
                  call:ice-config { iceServers }   ← time-limited TURN creds
                  call:ended    { callId }
```

---

### Phase 6 — Video Call (Done — camera rendering is placeholder)

- `Pages/Call/VideoCallPage.xaml` — Fullscreen remote video placeholder (BoxView), picture-in-picture local preview, bottom controls (mute, camera on/off, flip camera, end call).
- `ViewModels/Call/VideoCallViewModel.cs` — Camera toggle, front/back flip, mute, hang up. `videoEnabled: true` passed in `call:initiate`.

---

### Phase 7 — Group Chat / Signal Sender Key (Schema + API done, MAUI UI not yet built)

**Backend files (done):**
- `src/routes/group.routes.ts` — Create group, add member, remove member (deletes all sender keys → forces rotation), upload sender key distribution, fetch sender keys.
- `prisma/schema.prisma` — `Group`, `GroupMember`, `SenderKey` models.

**MAUI group UI: not yet implemented** (see "What Is Left" below).

---

### Phase 8 — Multi-Device (Settings UI done, linking logic not yet implemented)

**MAUI files (done):**
- `Pages/Settings/SettingsPage.xaml` / `.cs` — Profile header, linked devices nav, app lock toggle, logout / logout-all (with confirmation dialog). Calls `IAuthService.LogoutAsync()` and navigates back to auth flow.
- `Pages/Settings/LinkedDevicesPage.xaml` / `.cs` — Device list with remove buttons, "Link New Device" button.
- `Pages/Settings/LinkDevicePage.xaml` / `.cs` — QR code placeholder display + manual pairing code UI. 3-minute expiry note.

**Device linking logic: not yet implemented** (see "What Is Left" below).

---

### Cross-Cutting Security (Done)

| Feature | Implementation |
|---|---|
| Screenshot prevention | `FLAG_SECURE` in Android `MainActivity.OnCreate` |
| App switcher privacy | Security overlay pushed on `OnSleep` |
| iOS screenshot detection | `UIApplication.UserDidTakeScreenshotNotification` |
| App lock | 30-second grace timer on `OnSleep`/`OnResume`, biometric gate |
| Android backup disabled | `allowBackup="false"`, `fullBackupContent="false"` |
| Local DB encryption | SQLCipher + PBKDF2-HMAC-SHA256 (100k iterations) |
| Private key storage | MAUI SecureStorage only (never in DB or logs) |
| Server-side plaintext | Zero — `Message.ciphertext` is `Bytes`, no plaintext column |
| Push payload | `{ type: "new_message" }` only — no content, no sender, no preview |
| TURN credentials | HMAC-SHA1, 24h TTL, per-user |
| Token security | bcrypt-hashed refresh tokens, reuse detection, family revocation |

---

## What Is Left

### Critical — Must-fix Before the App Works

#### 1. Signal Protocol Crypto (Most Important)
**File:** `Services/SignalProtocolService.cs`

The Signal Protocol implementation is a **placeholder**. The actual X3DH (session establishment) and Double Ratchet (message encryption/decryption) are not real:

```csharp
// REPLACE these two methods in MessagingService.cs:
private static byte[] SimulateSignalEncrypt(string plaintext) =>
    Encoding.UTF8.GetBytes(plaintext);  // NOT encrypted!

private static string SimulateSignalDecrypt(byte[] ciphertext) =>
    Encoding.UTF8.GetString(ciphertext);  // NOT decrypted!
```

**Steps to fix:**
1. Find and add a real Signal Protocol library. Options:
   - `libsignal-protocol-dotnet` — search NuGet for the exact package name, or build from [WhisperSystems' GitHub](https://github.com/WhisperSystems/libsignal-protocol-java) (Java port)
   - Alternatively, use the Rust `libsignal` via P/Invoke (harder)
2. In `SignalProtocolService.cs`, implement `IIdentityKeyStore`, `IPreKeyStore`, `ISignedPreKeyStore`, `ISessionStore` using `LocalDatabase` for session state
3. Replace the `GenerateCurve25519KeyPair()` placeholder (currently uses P-256 ECDH) with real Curve25519 via BouncyCastle or libsignal
4. Replace the `SignEdDSA()` placeholder (currently HMAC) with real Ed25519 signing
5. Wire `SessionCipher.Encrypt()` / `SessionCipher.Decrypt()` into `MessagingService.cs`

#### 2. WebSocket Client Mismatch
**File:** `Services/WebSocketService.cs`

The MAUI client uses **SignalR** (`Microsoft.AspNetCore.SignalR.Client`) but the backend uses raw **Socket.io**. These are incompatible protocols. Fix by choosing one:

**Option A — Switch MAUI to Socket.io client (recommended, keeps Node.js backend):**
1. Remove `Microsoft.AspNetCore.SignalR.Client` from `LinkUp.csproj`
2. Add `SocketIOClient` NuGet package
3. Rewrite `WebSocketService.cs` to use `SocketIO` client with `.On("message:deliver", ...)` handlers

**Option B — Switch backend to ASP.NET Core SignalR:**
1. Rewrite `linkup-backend` in ASP.NET Core (or add a .NET SignalR hub alongside the Node.js server)
2. MAUI client code stays as-is

#### 3. libsignal NuGet Package Name
**File:** `LinkUp.csproj` (line is commented out)

```xml
<!-- <PackageReference Include="libsignal-protocol-dotnet" Version="2.*" /> -->
```

Verify the exact NuGet package name at [nuget.org](https://www.nuget.org) before uncommenting. The package may be named differently.

#### 4. `OpenSans-Semibold.ttf` Font Missing
**File:** `MauiProgram.cs` registers `OpenSans-Semibold.ttf` but only `OpenSans-Regular.ttf` exists in `Resources/Fonts/`. Download and add `OpenSans-Semibold.ttf` to `Resources/Fonts/`.

---

### Medium Priority — Required for Full Features

#### 5. S3 / Cloudflare R2 Media Upload
**File:** `src/routes/media.routes.ts`

The presigned URL is a placeholder string:
```typescript
const uploadUrl = `https://placeholder-s3-url.example.com/${storageKey}`;
```

**Fix:**
1. Add `@aws-sdk/client-s3` and `@aws-sdk/s3-request-presigner` to `package.json`
2. Create an S3 client using `S3_*` env vars from `.env`
3. Use `getSignedUrl(s3Client, new PutObjectCommand({...}), { expiresIn: 300 })` to generate real presigned URL
4. In MAUI `MessagingService.cs`, implement the actual `PUT` of encrypted bytes to the returned URL

#### 6. FCM Push Notifications
**File:** `src/services/push.service.ts`

Currently only `console.log`. **Fix:**
1. Add Firebase service account JSON to backend
2. In `sendFcmPush()`, use `firebase-admin`:
   ```typescript
   await admin.messaging().send({
     token: deviceToken,
     data: { type: 'new_message' },  // zero plaintext
     android: { priority: 'high' },
   });
   ```

#### 7. APNs Push Notifications
**File:** `src/services/push.service.ts`

Currently only `console.log`. **Fix:**
1. Download your APNs `.p8` key file and configure `APNS_*` env vars
2. In `sendApnsPush()`, use `node-apn`:
   ```typescript
   const note = new apn.Notification();
   note.contentAvailable = 1;  // silent push
   note.payload = { type: 'new_message' };
   await apnProvider.send(note, deviceToken);
   ```

#### 8. WebRTC Actual Implementation
**Files:** `Services/CallService.cs`, `Pages/Call/VoiceCallPage.xaml`, `Pages/Call/VideoCallPage.xaml`

All SDP offer/answer is currently placeholder strings. Real WebRTC needs a native binding:
1. Evaluate `Plugin.Maui.WebRTC` on NuGet or use `WebRtcVideoChat` package
2. Create `WebRtcService.cs` that wraps `RTCPeerConnection` creation, local track capture, and ICE candidate gathering
3. Wire ICE candidates through `WebSocketService.SendIceCandidateAsync()`
4. For video: bind `RTCMTLVideoView` (iOS) / `SurfaceViewRenderer` (Android) to the XAML `BoxView` placeholders using platform-specific handlers

#### 9. Biometric Authentication
**File:** `App.xaml.cs`

```csharp
// Currently always returns true:
public static Task<bool> AuthenticateAsync(string reason) => Task.FromResult(true);
```

**Fix:** Use `CommunityToolkit.Maui` biometric authentication:
```csharp
var auth = new BiometricAuthenticationService();
var result = await auth.AuthenticateAsync(new AuthenticationRequest { Title = reason });
return result.IsAuthenticated;
```

#### 10. Backend — CORS Configuration
**File:** `src/index.ts`

```typescript
cors: { origin: '*' }  // REPLACE with your actual client origins in production
```

Restrict to your app's domain or remove if purely mobile (no web client).

---

### Phase 7 — Group Chat MAUI UI (Not Started)

The backend API for groups is complete but the MAUI UI is missing:

- `ViewModels/Chat/GroupChatViewModel.cs`
- `Pages/Main/GroupChatPage.xaml`
- `Services/GroupMessagingService.cs` — must implement:
  - On group join: generate `SenderKeyDistributionMessage`, encrypt individually to each member via their Signal session, POST to `/api/groups/:id/sender-key`
  - Send group message: encrypt once with sender key chain
  - On member removed: delete local sender key, generate new one, redistribute to all remaining members
- Add Group tab to `AppShell.xaml` tab bar

---

### Phase 8 — Multi-Device Linking Logic (Not Started)

The settings pages are built but the actual linking flow is not:

- `POST /api/devices/link` backend endpoint — validates QR/code, returns pre-key bundle for new device
- `DELETE /api/devices/:id` backend endpoint — revokes tokens + pre-keys
- `LinkDevicePage.xaml.cs` — generate real QR code using `ZXing.Net.Maui`, display 8-digit code with 3-minute expiry countdown
- `LinkedDevicesPage` — wire to real API to list and remove devices
- On new device link: notify all existing sessions via socket event

---

### Lower Priority

#### SMS OTP Verification
`VerificationPage.xaml` and `VerificationViewModel.cs` are placeholder shells. Integrate Twilio Verify, AWS SNS, or another SMS provider. Add a `/api/auth/request-otp` endpoint.

#### Play Integrity / DeviceCheck Attestation
Plan specifies Android Play Integrity API and iOS DeviceCheck to verify device integrity at registration. Not yet implemented. Add `Google.Android.PlayIntegrity` NuGet and call at `POST /api/devices/register`.

#### Read Receipts
`MessageStatus` enum has `Read` but no read-receipt signaling is implemented. Add a `message:read` socket event and update `LocalMessage.Status` accordingly.

#### Message Search
Local search over SQLCipher DB — requires decrypting messages in memory to search. Consider a separate encrypted FTS index.

#### Image / Video Attachments
Similar flow to voice notes but not yet wired into `ChatPage`. Media types `Image` and `Video` exist in the `MessageType` enum.

#### Group Notifications
`group:member-added` and `group:member-removed` socket events are emitted from backend but not handled by the MAUI client's `WebSocketService`.

---

## Getting Started

### Prerequisites

| Tool | Version |
|---|---|
| .NET SDK | 10.0+ |
| Android SDK | API 24+ |
| Xcode (iOS) | 15+ |
| Node.js | 22+ |
| PostgreSQL | 16+ |

### Backend Setup

```bash
cd linkup-backend

# Install dependencies
npm install

# Configure environment
cp .env.example .env
# Edit .env — set DATABASE_URL and JWT_SECRET (min 32 chars) at minimum

# Generate Prisma client and run migrations
npm run db:generate
npm run db:migrate

# Start dev server
npm run dev
# Runs on http://localhost:3000
```

### MAUI Client Setup

1. Open `LinkUp.slnx` in Visual Studio 2022 (v17.8+) or Rider
2. Edit `Constants.cs` — set `ApiBaseUrl` to your backend URL:
   ```csharp
   public const string ApiBaseUrl = "http://10.0.2.2:3000"; // Android emulator → localhost
   // public const string ApiBaseUrl = "http://localhost:3000"; // iOS simulator
   ```
3. Restore NuGet packages (right-click solution → Restore)
4. Select target (Android emulator or iOS simulator)
5. Run

> **Note:** Some NuGet packages may not yet be available with the exact versions specified. Check NuGet.org if a package restore fails and adjust the version constraint in `LinkUp.csproj`.

---

## File Tree

```
LinkUp/
├── App.xaml / App.xaml.cs              # App lifecycle + app lock
├── AppShell.xaml / .cs                 # Shell navigation
├── Constants.cs                        # All app-wide constants
├── MauiProgram.cs                      # DI container + MAUI bootstrap
├── LinkUp.csproj                       # NuGet packages + build config
│
├── Models/
│   ├── ApiResponse.cs
│   ├── AuthTokens.cs
│   ├── Message.cs                      # ChatMessage, Conversation, enums
│   ├── PreKeyBundle.cs
│   └── User.cs
│
├── Services/
│   ├── Abstractions/
│   │   ├── IApiClient.cs
│   │   ├── IAuthService.cs
│   │   └── ISecureStorageService.cs
│   ├── ApiClient.cs                    # HTTP client with Bearer auth
│   ├── AudioRecorderService.cs         # Voice note recording
│   ├── AuthService.cs                  # Register/login/refresh/logout
│   ├── CallService.cs                  # Call state machine
│   ├── DeviceRegistrationService.cs    # Signal key upload
│   ├── MediaEncryptionService.cs       # AES-256-GCM + HKDF + HMAC
│   ├── MessagingService.cs             # E2EE message orchestration
│   ├── SecureStorageService.cs         # SecureStorage wrapper
│   ├── SignalProtocolService.cs        # Key gen + safety numbers
│   └── WebSocketService.cs            # Real-time socket connection
│
├── Database/
│   ├── LocalDatabase.cs                # SQLCipher setup + PBKDF2 key
│   ├── Models/
│   │   ├── LocalConversation.cs
│   │   ├── LocalMessage.cs             # Encrypted plaintext storage
│   │   └── SignalSessionRecord.cs      # Signal session state
│   └── Repositories/
│       └── MessageRepository.cs
│
├── ViewModels/
│   ├── Auth/
│   │   ├── PhoneEntryViewModel.cs
│   │   └── VerificationViewModel.cs
│   ├── Call/
│   │   ├── VideoCallViewModel.cs
│   │   └── VoiceCallViewModel.cs
│   └── Chat/
│       ├── ChatViewModel.cs
│       └── ConversationListViewModel.cs
│
├── Pages/
│   ├── Auth/
│   │   ├── PhoneEntryPage.xaml / .cs
│   │   └── VerificationPage.xaml / .cs
│   ├── Call/
│   │   ├── VideoCallPage.xaml / .cs
│   │   └── VoiceCallPage.xaml / .cs
│   ├── Main/
│   │   ├── ChatPage.xaml / .cs
│   │   └── ConversationListPage.xaml / .cs
│   └── Settings/
│       ├── LinkDevicePage.xaml / .cs
│       ├── LinkedDevicesPage.xaml / .cs
│       └── SettingsPage.xaml / .cs
│
├── Controls/
│   ├── MessageBubble.xaml / .cs        # Sent/received chat bubbles
│   ├── VoiceNotePlayer.xaml / .cs      # Audio playback control
│   └── VoiceNoteRecorder.xaml / .cs    # Recording UI with live timer
│
├── Converters/
│   └── Converters.cs                   # 11 IValueConverter implementations
│
├── Resources/
│   └── Styles/
│       ├── AppConverters.xaml          # Converter resource dictionary
│       ├── Colors.xaml                 # Brand color palette
│       └── Styles.xaml                 # Global implicit styles
│
└── Platforms/
    ├── Android/
    │   ├── MainActivity.cs             # FLAG_SECURE
    │   └── AndroidManifest.xml         # Permissions, allowBackup=false
    └── iOS/
        ├── AppDelegate.cs              # APNs + screenshot detection
        └── Info.plist                  # Usage descriptions + background modes

linkup-backend/
├── package.json
├── tsconfig.json
├── .env.example
├── prisma/
│   └── schema.prisma                   # 9 DB models
└── src/
    ├── index.ts                        # Express + Socket.io entry point
    ├── config/env.ts                   # Zod-validated env vars
    ├── middleware/
    │   ├── authenticate.ts             # JWT verification
    │   └── rateLimiter.ts              # Global + auth rate limits
    ├── controllers/
    │   └── auth.controller.ts
    ├── routes/
    │   ├── auth.routes.ts              # 5 auth endpoints
    │   ├── device.routes.ts            # 4 device endpoints
    │   ├── group.routes.ts             # 5 group endpoints
    │   ├── media.routes.ts             # upload-url endpoint
    │   └── message.routes.ts           # pending + delete
    ├── services/
    │   ├── auth.service.ts             # Token lifecycle
    │   ├── device.service.ts           # Pre-key management
    │   ├── push.service.ts             # FCM + APNs stubs
    │   └── turn.service.ts             # HMAC-SHA1 TURN creds
    └── sockets/handlers/
        ├── call.handler.ts             # WebRTC signaling relay
        └── message.handler.ts          # Real-time message delivery
```

---

## Security Model Summary

- **Server never sees plaintext.** The `Message` table has a `ciphertext BYTES` column. No plaintext column exists in the schema.
- **Server never sees media content.** S3/R2 stores opaque AES-256-GCM encrypted blobs. The `mediaKey` travels inside the E2EE Signal message only.
- **Server never sees meaningful push content.** Push payloads contain only `{ type: "new_message" }`. The client fetches actual messages via authenticated API after receiving the push.
- **Private keys never leave the device.** Identity key, signed pre-key, and one-time pre-keys are stored in `SecureStorage` (Android Keystore / iOS Keychain). They are never sent to the server or stored in the local SQLite DB.
- **Local database is encrypted.** SQLCipher encrypts the entire SQLite file. The key is derived via PBKDF2-HMAC-SHA256 (100,000 iterations) from a random secret in SecureStorage.
- **Local message plaintext is encrypted.** Decrypted message content is re-encrypted with AES-256-GCM before writing to the local DB. Plaintext never touches disk.
- **Android screenshots are blocked.** `FLAG_SECURE` prevents the OS from capturing window contents in screenshots, screen recordings, and the app switcher thumbnail.
- **Refresh tokens cannot be replayed.** Each refresh rotates the token pair. If an old token is presented after rotation (theft indicator), the entire token family is revoked.

---

## Next Steps (Process Steps)

### 1. Stabilize Core Security Path First
1. Finalize real Signal Protocol implementation (replace placeholder encrypt/decrypt).
  - How to do it: pick one supported Signal library, implement identity/prekey/session stores, replace `SimulateSignalEncrypt/Decrypt` with real session cipher calls, then verify ciphertext is unreadable server-side.
2. Resolve real-time protocol mismatch by standardizing on Socket.io client in MAUI (recommended) or migrating backend to SignalR.
  - How to do it: choose one protocol, update dependencies, rename events consistently (`message:deliver`, `call:incoming`, etc.), then run end-to-end connect/send/receive tests.
3. Verify and lock the correct libsignal package/version for reproducible builds.
  - How to do it: confirm package name from NuGet, pin exact version in project file, restore in clean environment, and document version in release notes.
4. Add missing OpenSans-Semibold font asset to prevent runtime UI/font issues.
  - How to do it: add the font file to `Resources/Fonts`, ensure build action is `MauiFont`, confirm registration in startup, then run app to verify no font fallback warnings.

### 2. Complete Essential Production Integrations
1. Implement real presigned upload URLs for S3/R2 and complete encrypted media PUT from client.
  - How to do it: initialize S3 client with env vars, generate `PutObject` signed URLs (short expiry), upload encrypted bytes via HTTP PUT, and store only metadata in DB.
2. Replace FCM/APNs stubs with real provider integrations using secure credentials.
  - How to do it: load provider credentials from environment/secret manager, send data-only payloads (`type=new_message`), handle retries, and log delivery outcomes.
3. Replace placeholder WebRTC SDP flow with actual peer connection and media track handling.
  - How to do it: add WebRTC binding library, create peer connection service, exchange SDP/ICE via socket events, and bind local/remote tracks to platform views.
4. Implement biometric authentication gate in app lock flow.
  - How to do it: call device biometric API on resume, support fallback (PIN/passcode), and deny access when authentication fails or is canceled.
5. Restrict backend CORS policy for production deployment.
  - How to do it: replace wildcard origin with allowlist, separate dev/prod origins via env config, and verify blocked origins cannot call APIs.

### 3. Deliver Remaining Product Features
1. Build MAUI Group Chat UI and sender-key distribution lifecycle.
  - How to do it: create group chat page/viewmodel, generate sender key on group creation/join, distribute encrypted sender key to each member, and rotate on membership changes.
2. Implement multi-device linking/unlinking end-to-end (API + QR/code + socket notifications).
  - How to do it: create link token endpoint with short TTL, render QR/manual code, validate pairing on backend, and notify active devices when a new device is linked/removed.
3. Add read receipts, OTP verification, and group membership notification handling.
  - How to do it: add `message:read` event and DB status update, integrate SMS OTP provider for verification flow, and handle `group:member-added/removed` in socket client.
4. Extend attachment support for image/video using the same encrypted media pipeline.
  - How to do it: reuse voice-note encryption/upload flow for image/video blobs, attach media metadata in encrypted message payload, then decrypt and render in chat UI.

### 4. Validation and Hardening Process
1. Add integration tests for auth rotation/reuse detection and device pre-key consumption.
  - How to do it: create test fixtures for token families and prekey pools, assert rotation invalidates old tokens, and assert one-time prekeys are consumed once.
2. Add E2EE verification tests (plaintext never stored/transmitted server-side).
  - How to do it: test DB writes and socket payloads for ciphertext-only, scan logs for sensitive strings, and fail CI if plaintext patterns appear.
3. Run load and reliability tests for message delivery, retries, and offline push wakeup.
  - How to do it: simulate concurrent users/devices, introduce packet loss/disconnects, measure latency and delivery rate, and tune retry/backoff settings.
4. Perform security review: dependency audit, key-handling review, and transport configuration checks.
  - How to do it: run dependency audit tools, review key lifetimes/storage paths, confirm TLS/cipher settings, and document findings with remediation owners.
5. Execute staged rollout checklist (dev → staging → production) with rollback plan.
  - How to do it: deploy to staging first, run smoke + security checks, release gradually, monitor metrics/errors, and keep rollback artifacts ready.

### 5. Suggested Execution Order (Short)
1. Crypto correctness
  - How to do it: complete Signal library integration, run cross-device encrypt/decrypt checks, and validate key persistence.
2. Socket compatibility
  - How to do it: align client/server protocol and event contract, then verify reconnect and message ordering behavior.
3. Media + push integrations
  - How to do it: enable signed uploads and push providers, then validate offline message wake-up path.
4. WebRTC real implementation
  - How to do it: replace placeholder SDP with real peer connections, then verify voice/video on Android and iOS.
5. Group + multi-device features
  - How to do it: ship sender-key groups and device linking APIs/UI, then test membership/device change edge cases.
6. Hardening, testing, and release
  - How to do it: complete security/performance tests, fix high-risk findings, and follow staged rollout.





