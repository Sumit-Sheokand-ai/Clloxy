-- Migration 010: Conversation settings + group extensions
-- Per-conversation client preferences (server-side for cross-device sync)

CREATE TABLE IF NOT EXISTS conversation_settings (
  owner_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  peer_id UUID REFERENCES users(id) ON DELETE CASCADE,
  group_id UUID REFERENCES groups_tbl(id) ON DELETE CASCADE,
  is_pinned BOOLEAN DEFAULT false,
  is_archived BOOLEAN DEFAULT false,
  is_muted BOOLEAN DEFAULT false,
  muted_until TIMESTAMPTZ,
  disappear_timer_seconds INT DEFAULT 0,
  chat_color VARCHAR(20),
  updated_at TIMESTAMPTZ DEFAULT NOW(),
  CONSTRAINT cs_has_target CHECK (peer_id IS NOT NULL OR group_id IS NOT NULL)
);

-- Partial unique index: one row per (owner, peer)
CREATE UNIQUE INDEX IF NOT EXISTS idx_cs_owner_peer
  ON conversation_settings (owner_id, peer_id)
  WHERE peer_id IS NOT NULL;

-- Partial unique index: one row per (owner, group)
CREATE UNIQUE INDEX IF NOT EXISTS idx_cs_owner_group
  ON conversation_settings (owner_id, group_id)
  WHERE group_id IS NOT NULL;

-- Group join approval requests
CREATE TABLE IF NOT EXISTS group_join_requests (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  group_id UUID NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  requested_at TIMESTAMPTZ DEFAULT NOW(),
  status VARCHAR(10) DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED')),
  UNIQUE (group_id, user_id)
);

-- Pinned messages per group + join approval flag
ALTER TABLE groups_tbl
  ADD COLUMN IF NOT EXISTS pinned_message_id UUID REFERENCES messages(id),
  ADD COLUMN IF NOT EXISTS requires_approval BOOLEAN DEFAULT false;

-- Index for fast conversation list queries
CREATE INDEX IF NOT EXISTS idx_cs_owner_pinned
  ON conversation_settings (owner_id, is_pinned)
  WHERE is_archived = false;

CREATE INDEX IF NOT EXISTS idx_cs_owner_archived
  ON conversation_settings (owner_id, is_archived);

CREATE INDEX IF NOT EXISTS idx_group_join_requests_group
  ON group_join_requests (group_id, status);
