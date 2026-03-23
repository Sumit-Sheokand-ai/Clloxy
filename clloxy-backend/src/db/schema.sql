-- Users
CREATE TABLE users (
  id             UUID          DEFAULT gen_random_uuid() PRIMARY KEY,
  phone          VARCHAR(20)   NOT NULL UNIQUE,
  display_name   VARCHAR(100)  NOT NULL,
  avatar_url     VARCHAR(500),
  created_at     TIMESTAMPTZ   DEFAULT NOW(),
  updated_at     TIMESTAMPTZ   DEFAULT NOW()
);

-- Refresh tokens
CREATE TABLE refresh_tokens (
  id          UUID          DEFAULT gen_random_uuid() PRIMARY KEY,
  token_hash  VARCHAR(100)  NOT NULL UNIQUE,
  user_id     UUID          NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  device_id   UUID,
  family_id   UUID          NOT NULL,
  issued_at   TIMESTAMPTZ   DEFAULT NOW(),
  expires_at  TIMESTAMPTZ   NOT NULL,
  revoked_at  TIMESTAMPTZ,
  ip_address  VARCHAR(45)
);
CREATE INDEX idx_rt_user   ON refresh_tokens(user_id);
CREATE INDEX idx_rt_family ON refresh_tokens(family_id);

-- OTP codes
CREATE TABLE otp_codes (
  id           UUID         DEFAULT gen_random_uuid() PRIMARY KEY,
  phone        VARCHAR(20)  NOT NULL,
  code_hash    VARCHAR(100) NOT NULL,
  purpose      VARCHAR(10)  NOT NULL CHECK (purpose IN ('REGISTER', 'LOGIN')),
  created_at   TIMESTAMPTZ  DEFAULT NOW(),
  expires_at   TIMESTAMPTZ  NOT NULL,
  used_at      TIMESTAMPTZ,
  attempts     SMALLINT     DEFAULT 0,
  locked_until TIMESTAMPTZ
);
CREATE INDEX idx_otp_phone ON otp_codes(phone, expires_at);

-- Devices
CREATE TABLE devices (
  id                       UUID        DEFAULT gen_random_uuid() PRIMARY KEY,
  user_id                  UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  registration_id          INTEGER     NOT NULL,
  identity_key_public      BYTEA       NOT NULL,
  signed_pre_key_id        INTEGER     NOT NULL,
  signed_pre_key_public    BYTEA       NOT NULL,
  signed_pre_key_signature BYTEA       NOT NULL,
  push_token               VARCHAR(500),
  push_platform            VARCHAR(4)  CHECK (push_platform IN ('FCM', 'APNS')),
  created_at               TIMESTAMPTZ DEFAULT NOW(),
  linked_at                TIMESTAMPTZ
);
CREATE INDEX idx_devices_user ON devices(user_id);

-- One-time pre-keys
CREATE TABLE one_time_pre_keys (
  id         UUID        DEFAULT gen_random_uuid() PRIMARY KEY,
  key_id     INTEGER     NOT NULL,
  public_key BYTEA       NOT NULL,
  device_id  UUID        NOT NULL REFERENCES devices(id) ON DELETE CASCADE,
  used_at    TIMESTAMPTZ,
  UNIQUE (device_id, key_id)
);

-- Messages (ciphertext only — no plaintext ever)
CREATE TABLE messages (
  id                  UUID        DEFAULT gen_random_uuid() PRIMARY KEY,
  sender_id           UUID        NOT NULL REFERENCES users(id),
  recipient_id        UUID        NOT NULL REFERENCES users(id),
  sender_device_id    UUID        NOT NULL REFERENCES devices(id),
  recipient_device_id UUID        NOT NULL REFERENCES devices(id),
  ciphertext          BYTEA       NOT NULL,
  message_type        VARCHAR(7)  NOT NULL CHECK (message_type IN ('WHISPER', 'PREKEY')),
  server_timestamp    TIMESTAMPTZ DEFAULT NOW(),
  delivered_at        TIMESTAMPTZ,
  media_attachment_id UUID
);
CREATE INDEX idx_msg_recipient ON messages(recipient_id, delivered_at);

-- Media attachments
CREATE TABLE media_attachments (
  id             UUID         DEFAULT gen_random_uuid() PRIMARY KEY,
  uploader_id    UUID         NOT NULL REFERENCES users(id),
  storage_key    VARCHAR(500) NOT NULL,
  encrypted_size BIGINT       NOT NULL,
  mime_type      VARCHAR(100),
  created_at     TIMESTAMPTZ  DEFAULT NOW(),
  expires_at     TIMESTAMPTZ
);

-- Groups
CREATE TABLE groups_tbl (
  id          UUID         DEFAULT gen_random_uuid() PRIMARY KEY,
  name        VARCHAR(100) NOT NULL,
  avatar_url  VARCHAR(500),
  created_by  UUID         NOT NULL REFERENCES users(id),
  created_at  TIMESTAMPTZ  DEFAULT NOW(),
  updated_at  TIMESTAMPTZ  DEFAULT NOW()
);

-- Group members
CREATE TABLE group_members (
  id         UUID        DEFAULT gen_random_uuid() PRIMARY KEY,
  group_id   UUID        NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  user_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  role       VARCHAR(6)  DEFAULT 'MEMBER' CHECK (role IN ('ADMIN', 'MEMBER')),
  joined_at  TIMESTAMPTZ DEFAULT NOW(),
  removed_at TIMESTAMPTZ,
  UNIQUE (group_id, user_id)
);

-- Sender keys (Signal group crypto)
CREATE TABLE sender_keys (
  id                   UUID  DEFAULT gen_random_uuid() PRIMARY KEY,
  group_id             UUID  NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  device_id            UUID  NOT NULL REFERENCES devices(id) ON DELETE CASCADE,
  distribution_id      UUID  NOT NULL,
  distribution_message BYTEA NOT NULL,
  UNIQUE (group_id, device_id)
);
