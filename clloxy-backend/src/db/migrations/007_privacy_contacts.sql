-- Migration 007: Privacy columns, contacts table, user settings, sticker installs, scheduled messages

CREATE TABLE IF NOT EXISTS contacts (
  owner_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  contact_user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  nickname VARCHAR(50),
  added_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (owner_id, contact_user_id)
);
CREATE INDEX IF NOT EXISTS idx_contacts_owner ON contacts(owner_id);

ALTER TABLE users ADD COLUMN IF NOT EXISTS phone_hash VARCHAR(64) UNIQUE;
CREATE INDEX IF NOT EXISTS idx_users_phone_hash ON users(phone_hash);
ALTER TABLE users ADD COLUMN IF NOT EXISTS about_visibility VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS status_visibility VARCHAR(10) DEFAULT 'CONTACTS';
ALTER TABLE users ADD COLUMN IF NOT EXISTS read_receipts_enabled BOOLEAN DEFAULT true;
ALTER TABLE users ADD COLUMN IF NOT EXISTS silence_unknown_callers BOOLEAN DEFAULT false;
ALTER TABLE users ADD COLUMN IF NOT EXISTS global_disappear_timer_seconds INT DEFAULT 0;

CREATE TABLE IF NOT EXISTS user_sticker_packs (
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  pack_id UUID NOT NULL REFERENCES sticker_packs(id) ON DELETE CASCADE,
  installed_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (user_id, pack_id)
);

CREATE TABLE IF NOT EXISTS scheduled_messages (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  sender_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  recipient_id UUID REFERENCES users(id) ON DELETE CASCADE,
  group_id UUID REFERENCES groups_tbl(id) ON DELETE CASCADE,
  ciphertext BYTEA NOT NULL,
  scheduled_at TIMESTAMPTZ NOT NULL,
  sent_at TIMESTAMPTZ,
  created_at TIMESTAMPTZ DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_scheduled_messages_pending
  ON scheduled_messages(scheduled_at) WHERE sent_at IS NULL;
