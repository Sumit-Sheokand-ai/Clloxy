-- Migration 011: Encrypted backups + device enhancements for multi-device support

-- Device enhancements (multi-device listing and labelling)
ALTER TABLE devices ADD COLUMN IF NOT EXISTS device_label   VARCHAR(100);
ALTER TABLE devices ADD COLUMN IF NOT EXISTS platform       VARCHAR(20);
ALTER TABLE devices ADD COLUMN IF NOT EXISTS last_active_at TIMESTAMPTZ;

CREATE INDEX IF NOT EXISTS idx_devices_user_active
  ON devices(user_id, last_active_at DESC NULLS LAST);

-- Encrypted backup records
CREATE TABLE IF NOT EXISTS backup_records (
  id             UUID         DEFAULT gen_random_uuid() PRIMARY KEY,
  user_id        UUID         NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  storage_key    VARCHAR(500) NOT NULL,
  encrypted_size BIGINT,
  key_hash       VARCHAR(64),         -- sha256(userKey) for key verification; never the key itself
  created_at     TIMESTAMPTZ  DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_backup_records_user
  ON backup_records(user_id, created_at DESC);

-- Backfill last_active_at from created_at for existing devices
UPDATE devices SET last_active_at = created_at WHERE last_active_at IS NULL;

-- Ensure otp_codes has user_id FK column (some older setups may not have it)
ALTER TABLE otp_codes ADD COLUMN IF NOT EXISTS user_id UUID REFERENCES users(id) ON DELETE CASCADE;

-- Ensure messages.read_at exists (may be missing if migration 002 was not run)
ALTER TABLE messages ADD COLUMN IF NOT EXISTS read_at TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS deleted_at TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS deleted_by UUID REFERENCES users(id);

-- Ensure users has all required privacy columns
ALTER TABLE users ADD COLUMN IF NOT EXISTS last_seen_at                  TIMESTAMPTZ;
ALTER TABLE users ADD COLUMN IF NOT EXISTS show_last_seen                BOOLEAN DEFAULT true;
ALTER TABLE users ADD COLUMN IF NOT EXISTS last_seen_visibility          VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS profile_photo_visibility      VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS about_visibility              VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS status_visibility             VARCHAR(10) DEFAULT 'CONTACTS';
ALTER TABLE users ADD COLUMN IF NOT EXISTS groups_who_can_add            VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS read_receipts_enabled         BOOLEAN DEFAULT true;
ALTER TABLE users ADD COLUMN IF NOT EXISTS silence_unknown_callers       BOOLEAN DEFAULT false;
ALTER TABLE users ADD COLUMN IF NOT EXISTS global_disappear_timer_seconds INT DEFAULT 0;
ALTER TABLE users ADD COLUMN IF NOT EXISTS about                         VARCHAR(139) DEFAULT 'Hey there! I am using Clloxy.';
ALTER TABLE users ADD COLUMN IF NOT EXISTS phone_hash                    VARCHAR(64);
ALTER TABLE users ADD COLUMN IF NOT EXISTS two_step_pin_hash             VARCHAR(60);
ALTER TABLE users ADD COLUMN IF NOT EXISTS two_step_hint                 VARCHAR(25);
ALTER TABLE users ADD COLUMN IF NOT EXISTS two_step_enabled_at           TIMESTAMPTZ;
ALTER TABLE users ADD COLUMN IF NOT EXISTS deletion_requested_at         TIMESTAMPTZ;
ALTER TABLE users ADD COLUMN IF NOT EXISTS deleted_at                    TIMESTAMPTZ;

CREATE UNIQUE INDEX IF NOT EXISTS idx_users_phone_hash_uniq ON users(phone_hash) WHERE phone_hash IS NOT NULL;

-- Ensure groups_tbl has all required columns
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS description               TEXT;
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS invite_token              VARCHAR(32) UNIQUE;
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS requires_approval         BOOLEAN DEFAULT false;
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS send_messages_restriction VARCHAR(10) DEFAULT 'ALL';
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS edit_info_restriction     VARCHAR(10) DEFAULT 'ALL';
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS pinned_message_id         UUID REFERENCES messages(id);

-- Ensure messages has all reply/edit columns
ALTER TABLE messages ADD COLUMN IF NOT EXISTS reply_to_message_id UUID REFERENCES messages(id) ON DELETE SET NULL;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS reply_to_sender_id  UUID;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS reply_to_preview    TEXT;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS edited_at           TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS view_once           BOOLEAN DEFAULT false;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS media_id            UUID;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS content_type        VARCHAR(20) DEFAULT 'text';
ALTER TABLE messages ADD COLUMN IF NOT EXISTS expires_at          TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS mentions            UUID[];

-- Indexes for expiry enforcement (scheduler)
CREATE INDEX IF NOT EXISTS idx_messages_expires
  ON messages(expires_at) WHERE expires_at IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_status_expires
  ON user_status(expires_at) WHERE expires_at IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_media_ttl
  ON media_attachments(ttl_expires_at) WHERE ttl_expires_at IS NOT NULL;
