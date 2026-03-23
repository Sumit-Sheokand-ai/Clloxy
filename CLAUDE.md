# Clloxy — Claude Code Project Guide

## Project Overview

**Clloxy** is a WhatsApp-class, Signal-protocol E2EE messaging app.
- **Display name:** Clloxy (all user-facing labels, app title, docs)
- **Internal namespace:** `LinkUp.*` (C# namespaces, XAML class refs — do NOT rename to Clloxy)
- **Production backend:** `https://clloxy-production.up.railway.app`
- **GitHub:** `https://github.com/Sumit-Sheokand-ai/Clloxy`

## Repository Structure

```
Clloxy/                          # repo root
├── Clloxy/                      # .NET MAUI 10 client (Android + iOS)
│   ├── Clloxy.csproj
│   ├── Clloxy.slnx
│   ├── MauiProgram.cs           # DI registrations
│   ├── AppShell.xaml.cs         # Route registrations
│   ├── Services/                # ApiClient, AuthService, SignalProtocolService, etc.
│   ├── ViewModels/              # CommunityToolkit.Mvvm ObservableObject VMs
│   │   ├── Auth/  Call/  Chat/  Channel/  Group/  Settings/  Status/
│   ├── Pages/                   # MAUI ContentPages
│   │   ├── Auth/  Call/  Group/  Main/  Settings/  Status/
│   └── Platforms/Android  iOS  Windows  MacCatalyst
├── Clloxy.Android.Signal/       # Android native Signal JNI binding
├── clloxy-backend/              # Node.js 22 + TypeScript + Express 5
│   ├── src/
│   │   ├── routes/              # REST API routes
│   │   ├── websocket/handlers/  # Socket.io event handlers
│   │   ├── services/            # Business logic
│   │   ├── db/migrations/       # Raw SQL migrations (001–012)
│   │   └── __tests__/           # Vitest unit tests
│   ├── prisma/schema.prisma     # Schema reference (runtime uses raw pg)
│   └── package.json
├── mcp-servers/                 # Claude Code MCP integrations
│   ├── oracle-mcp/              # Oracle DB access
│   ├── twilio-mcp/              # Twilio SMS
│   └── resend-mcp/              # Resend email
├── .github/workflows/
│   ├── backend-ci.yml           # Vitest + PostgreSQL CI
│   └── maui-build.yml           # Android + iOS build CI
└── scripts/build-libsignal-android.sh
```

## Tech Stack

| Layer | Technology |
|---|---|
| Mobile | .NET MAUI 10, C#/XAML, CommunityToolkit.Mvvm |
| E2EE | Signal Protocol (X3DH + Double Ratchet), AES-256-GCM, HKDF-SHA256 |
| Local DB | SQLite via SQLite-net-pcl, encrypted with SQLCipher |
| Backend | Node.js 22, TypeScript, Express 5, Socket.io |
| DB | PostgreSQL 16 (Prisma schema-only; raw `pg` at runtime) |
| Cache | Redis (Upstash) |
| Calls | LiveKit (WebRTC) |
| Push | Firebase FCM + Apple APNs |
| Media | Cloudflare R2 (presigned URLs, AES-256-GCM blobs) |
| Testing | Vitest + Supertest |

## Critical Naming Convention

**Always preserve this distinction:**
- `namespace LinkUp` / `using LinkUp.*` / `x:Class="LinkUp.*"` / `clr-namespace:LinkUp` → **keep as LinkUp** (internal code identifiers)
- App title, `android:label`, iOS plist strings, README, UI text → **Clloxy** (user-facing)
- Crypto labels: `"LinkUp X3DH v1"`, `"LinkUp Ratchet"`, `"LinkUp SenderKey"` → **keep as LinkUp** (protocol constants, changing breaks key derivation)
- Deep links: `linkup://` → **keep as linkup** (registered URI scheme)

## Development Commands

### Backend
```bash
cd clloxy-backend
npm run dev          # ts-node dev server
npm run build        # tsc compile
npm test             # Vitest
npm run test:coverage
npm audit            # dependency vulnerability check
```

### MAUI (from Clloxy/ directory)
```bash
dotnet build
dotnet build -f net10.0-android
dotnet build -f net10.0-ios
```

### Database Migrations
```bash
# Apply raw SQL migrations in order
psql $DATABASE_URL -f clloxy-backend/src/db/migrations/012_whatsapp_features.sql
# Prisma is schema-reference only — do NOT run prisma migrate dev in production
```

## Architecture Patterns

### MAUI ViewModels
- Inherit `ObservableObject` (CommunityToolkit.Mvvm)
- Use `IApiClient` (not `ApiClient` directly) for DI
- Use convenience methods: `GetDataAsync<T>`, `PostDataAsync<T>`, `PostVoidAsync`, `PutVoidAsync`, `DeleteVoidAsync`
- Register as `AddTransient<>` in `MauiProgram.cs`
- Register routes in `AppShell.xaml.cs`

### Backend Routes
- All routes require `authenticate` middleware except auth endpoints
- Use raw `pg` pool queries (not Prisma runtime)
- Zod validation on request bodies
- Rate limiting via `rateLimiter` middleware

### Adding a New Feature
1. Add SQL migration: `clloxy-backend/src/db/migrations/0NN_name.sql`
2. Update `prisma/schema.prisma` (reference only)
3. Add/update route file in `src/routes/`
4. Register route in `src/index.ts`
5. Add MAUI ViewModel in `Clloxy/ViewModels/`
6. Add MAUI Page in `Clloxy/Pages/`
7. Register VM + Page in `MauiProgram.cs`
8. Register route in `AppShell.xaml.cs`

## Implemented Features (Phase 11 complete)

All WhatsApp feature-parity work done:
- Pinned messages (max 3, with duration/expiry)
- Kept messages (25-day protection from disappearing)
- Chat folders (UNREAD/GROUPS system + CUSTOM)
- Quick replies (`/shortcut` → message)
- Away message (auto-reply with audience targeting)
- Status custom audience (CONTACTS / CONTACTS_EXCEPT / CUSTOM)
- Privacy checkup page + strict-settings batch apply
- Group events CRUD + RSVP
- Group drop-in voice chat (persistent LiveKit room)
- Channel post pinning, starring, reporting
- Message forwarding limits (max 5 recipients, server-enforced)
- `blockUnknownMessages`, `blockExport`, `blockForward`, `blockScreenshot`

## Environment Variables (backend)

Required in `clloxy-backend/.env`:
```
DATABASE_URL=
REDIS_URL=
JWT_SECRET=
REFRESH_SECRET=
FIREBASE_SERVICE_ACCOUNT_JSON=
LIVEKIT_API_KEY=
LIVEKIT_API_SECRET=
LIVEKIT_URL=
CLOUDFLARE_R2_*=
TURN_SECRET=
```
