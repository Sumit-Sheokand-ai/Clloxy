-- Phase 2 feature columns and tables

-- Message enhancements
ALTER TABLE messages ADD COLUMN IF NOT EXISTS read_at      TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS deleted_at   TIMESTAMPTZ;
ALTER TABLE messages ADD COLUMN IF NOT EXISTS deleted_by   UUID REFERENCES users(id);
ALTER TABLE messages ADD COLUMN IF NOT EXISTS expires_at   TIMESTAMPTZ;

-- User enhancements
ALTER TABLE users ADD COLUMN IF NOT EXISTS last_seen_at          TIMESTAMPTZ;
ALTER TABLE users ADD COLUMN IF NOT EXISTS show_last_seen        BOOLEAN DEFAULT true;
ALTER TABLE users ADD COLUMN IF NOT EXISTS phone_hash            VARCHAR(64);
ALTER TABLE users ADD COLUMN IF NOT EXISTS deletion_requested_at TIMESTAMPTZ;
ALTER TABLE users ADD COLUMN IF NOT EXISTS deleted_at            TIMESTAMPTZ;

-- User blocking
CREATE TABLE IF NOT EXISTS user_blocks (
  id         UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  blocker_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  blocked_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  created_at TIMESTAMPTZ DEFAULT NOW(),
  UNIQUE(blocker_id, blocked_id)
);

-- Message reactions (one reaction per user per message — upsert on emoji change)
CREATE TABLE IF NOT EXISTS message_reactions (
  id         UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  message_id UUID NOT NULL REFERENCES messages(id) ON DELETE CASCADE,
  user_id    UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  emoji      VARCHAR(8) NOT NULL,
  created_at TIMESTAMPTZ DEFAULT NOW(),
  UNIQUE(message_id, user_id)
);

-- Indexes
CREATE INDEX IF NOT EXISTS idx_msg_read     ON messages(recipient_id, read_at)  WHERE read_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_msg_expires  ON messages(expires_at)             WHERE expires_at IS NOT NULL;
CREATE INDEX IF NOT EXISTS idx_users_phone_hash ON users(phone_hash);
CREATE INDEX IF NOT EXISTS idx_blocks_blocker   ON user_blocks(blocker_id);
CREATE INDEX IF NOT EXISTS idx_reactions_msg    ON message_reactions(message_id);

-- Populate phone_hash for existing users (SHA-256 of E.164 phone number)
-- Run: UPDATE users SET phone_hash = encode(digest(phone, 'sha256'), 'hex') WHERE phone_hash IS NULL;
-- Requires pgcrypto extension: CREATE EXTENSION IF NOT EXISTS pgcrypto;
