-- ============================================================
-- Migration 012: WhatsApp Feature Parity
-- All new tables and column additions for the full feature set
-- ============================================================

-- ---- Alter messages: forwarding tracking + group support ----
ALTER TABLE messages
  ADD COLUMN IF NOT EXISTS is_forwarded   BOOLEAN NOT NULL DEFAULT FALSE,
  ADD COLUMN IF NOT EXISTS forward_count  INT     NOT NULL DEFAULT 0,
  ADD COLUMN IF NOT EXISTS group_id       UUID    REFERENCES groups_tbl(id) ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS idx_messages_group_id ON messages(group_id);

-- ---- Alter media_attachments: duration metadata ----
ALTER TABLE media_attachments
  ADD COLUMN IF NOT EXISTS duration_seconds INT NULL;

-- ---- Alter groups_tbl: voice chat + admin review mode ----
ALTER TABLE groups_tbl
  ADD COLUMN IF NOT EXISTS voice_chat_room_id   TEXT NULL,
  ADD COLUMN IF NOT EXISTS voice_chat_active_at TIMESTAMPTZ NULL;

-- Expand send_messages_restriction to allow ADMIN_REVIEW
ALTER TABLE groups_tbl
  ALTER COLUMN send_messages_restriction TYPE TEXT;

-- ---- Alter conversation_settings: advanced privacy + pin order ----
ALTER TABLE conversation_settings
  ADD COLUMN IF NOT EXISTS pin_order          INT     NULL,
  ADD COLUMN IF NOT EXISTS block_export       BOOLEAN NOT NULL DEFAULT FALSE,
  ADD COLUMN IF NOT EXISTS block_forward      BOOLEAN NOT NULL DEFAULT FALSE,
  ADD COLUMN IF NOT EXISTS block_screenshot   BOOLEAN NOT NULL DEFAULT FALSE,
  ADD COLUMN IF NOT EXISTS chat_wallpaper     TEXT    NULL;

-- ---- Alter users: block unknown messages ----
ALTER TABLE users
  ADD COLUMN IF NOT EXISTS block_unknown_messages BOOLEAN NOT NULL DEFAULT FALSE;

-- ---- Alter user_status: audience + mentions + question sticker ----
ALTER TABLE user_status
  ADD COLUMN IF NOT EXISTS audience_type      TEXT        NOT NULL DEFAULT 'CONTACTS',
  ADD COLUMN IF NOT EXISTS mentioned_user_ids UUID[]      NOT NULL DEFAULT '{}',
  ADD COLUMN IF NOT EXISTS poll_question      TEXT        NULL,
  ADD COLUMN IF NOT EXISTS poll_options       JSONB       NULL;

-- ---- Alter channels: retention + enforcement ----
ALTER TABLE channels
  ADD COLUMN IF NOT EXISTS retention_days     INT     NOT NULL DEFAULT 30,
  ADD COLUMN IF NOT EXISTS is_restricted      BOOLEAN NOT NULL DEFAULT FALSE,
  ADD COLUMN IF NOT EXISTS restriction_reason TEXT    NULL;

-- ---- Alter channel_posts: isPinned ----
ALTER TABLE channel_posts
  ADD COLUMN IF NOT EXISTS is_pinned BOOLEAN NOT NULL DEFAULT FALSE;

-- ---- New: pinned_messages ----
CREATE TABLE IF NOT EXISTS pinned_messages (
  id          UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  peer_id     UUID        NULL,         -- for DM pins
  group_id    UUID        NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  message_id  UUID        NOT NULL REFERENCES messages(id) ON DELETE CASCADE,
  pinned_by_id UUID       NOT NULL,
  duration    TEXT        NOT NULL DEFAULT '7d',
  pinned_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  expires_at  TIMESTAMPTZ NULL
);
CREATE INDEX IF NOT EXISTS idx_pinned_peer    ON pinned_messages(peer_id)  WHERE peer_id  IS NOT NULL;
CREATE INDEX IF NOT EXISTS idx_pinned_group   ON pinned_messages(group_id) WHERE group_id IS NOT NULL;

-- ---- New: kept_messages ----
CREATE TABLE IF NOT EXISTS kept_messages (
  user_id             UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  message_id          UUID        NOT NULL REFERENCES messages(id) ON DELETE CASCADE,
  kept_at             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  unkeep_blocked_at   TIMESTAMPTZ NOT NULL,
  PRIMARY KEY (user_id, message_id)
);

-- ---- New: chat_folders ----
CREATE TABLE IF NOT EXISTS chat_folders (
  id               UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id          UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  name             TEXT        NOT NULL,
  filter_type      TEXT        NOT NULL DEFAULT 'CUSTOM',
  sort_order       INT         NOT NULL DEFAULT 0,
  conversation_ids UUID[]      NOT NULL DEFAULT '{}',
  created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at       TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_chat_folders_user ON chat_folders(user_id);

-- ---- New: quick_replies ----
CREATE TABLE IF NOT EXISTS quick_replies (
  id         UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  shortcut   VARCHAR(25) NOT NULL,
  message    VARCHAR(1000) NOT NULL,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  UNIQUE(user_id, shortcut)
);

-- ---- New: away_messages ----
CREATE TABLE IF NOT EXISTS away_messages (
  id         UUID         PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id    UUID         NOT NULL UNIQUE REFERENCES users(id) ON DELETE CASCADE,
  is_enabled BOOLEAN      NOT NULL DEFAULT FALSE,
  message    VARCHAR(1000) NOT NULL DEFAULT '',
  schedule   JSONB        NULL,
  audience   TEXT         NOT NULL DEFAULT 'ALL',
  updated_at TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);

-- ---- New: group_events ----
CREATE TABLE IF NOT EXISTS group_events (
  id            UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  group_id      UUID        NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  created_by_id UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  title         VARCHAR(200) NOT NULL,
  description   VARCHAR(1000) NULL,
  event_at      TIMESTAMPTZ NOT NULL,
  location      VARCHAR(300) NULL,
  is_pinned     BOOLEAN     NOT NULL DEFAULT FALSE,
  created_at    TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_group_events_group ON group_events(group_id, event_at);

-- ---- New: group_event_rsvps ----
CREATE TABLE IF NOT EXISTS group_event_rsvps (
  event_id UUID        NOT NULL REFERENCES group_events(id) ON DELETE CASCADE,
  user_id  UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  response TEXT        NOT NULL DEFAULT 'GOING',
  rsvped_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  PRIMARY KEY (event_id, user_id)
);

-- ---- New: group_member_tags ----
CREATE TABLE IF NOT EXISTS group_member_tags (
  group_id  UUID        NOT NULL,
  member_id UUID        NOT NULL,
  owner_id  UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  tag       VARCHAR(60) NOT NULL,
  PRIMARY KEY (group_id, member_id, owner_id),
  FOREIGN KEY (group_id, member_id) REFERENCES group_members(group_id, user_id) ON DELETE CASCADE
);

-- ---- New: group_message_queue ----
CREATE TABLE IF NOT EXISTS group_message_queue (
  id           UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  group_id     UUID        NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  sender_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  ciphertext   BYTEA       NOT NULL,
  content_type TEXT        NOT NULL DEFAULT 'text',
  queued_at    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  reviewed_at  TIMESTAMPTZ NULL,
  approved     BOOLEAN     NULL,
  reviewer_id  UUID        NULL REFERENCES users(id)
);
CREATE INDEX IF NOT EXISTS idx_gmq_group ON group_message_queue(group_id) WHERE reviewed_at IS NULL;

-- ---- New: starred_channel_posts ----
CREATE TABLE IF NOT EXISTS starred_channel_posts (
  user_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  post_id    UUID        NOT NULL REFERENCES channel_posts(id) ON DELETE CASCADE,
  starred_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  PRIMARY KEY (user_id, post_id)
);

-- ---- New: channel_reports ----
CREATE TABLE IF NOT EXISTS channel_reports (
  id          UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  channel_id  UUID        NOT NULL REFERENCES channels(id) ON DELETE CASCADE,
  reporter_id UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  reason      VARCHAR(500) NOT NULL,
  created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- ---- New: status_privacy_custom_list ----
CREATE TABLE IF NOT EXISTS status_privacy_custom_list (
  user_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  contact_id UUID        NOT NULL,
  added_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  PRIMARY KEY (user_id, contact_id)
);

-- ---- New: status_poll_answers ----
CREATE TABLE IF NOT EXISTS status_poll_answers (
  id         UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
  status_id  UUID        NOT NULL REFERENCES user_status(id) ON DELETE CASCADE,
  user_id    UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  answer     VARCHAR(500) NOT NULL,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  UNIQUE(status_id, user_id)
);
