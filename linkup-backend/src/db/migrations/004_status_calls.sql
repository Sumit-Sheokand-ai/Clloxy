-- Migration 004: User status/stories, about field, call logs, group enhancements, mentions

ALTER TABLE users ADD COLUMN IF NOT EXISTS about VARCHAR(139) DEFAULT 'Hey there! I am using Clloxy.';
ALTER TABLE users ADD COLUMN IF NOT EXISTS last_seen_visibility VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS profile_photo_visibility VARCHAR(10) DEFAULT 'EVERYONE';
ALTER TABLE users ADD COLUMN IF NOT EXISTS groups_who_can_add VARCHAR(10) DEFAULT 'EVERYONE';

ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS description TEXT;
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS invite_token VARCHAR(32) UNIQUE;
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS avatar_url TEXT;

ALTER TABLE messages ADD COLUMN IF NOT EXISTS mentions UUID[];

CREATE TABLE IF NOT EXISTS user_status (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  media_id UUID,
  media_url TEXT,
  caption TEXT,
  created_at TIMESTAMPTZ DEFAULT NOW(),
  expires_at TIMESTAMPTZ DEFAULT NOW() + INTERVAL '24 hours'
);

CREATE TABLE IF NOT EXISTS status_views (
  status_id UUID NOT NULL REFERENCES user_status(id) ON DELETE CASCADE,
  viewer_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  viewed_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (status_id, viewer_id)
);

CREATE TABLE IF NOT EXISTS call_logs (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  initiator_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  recipient_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  call_type VARCHAR(10) NOT NULL,
  started_at TIMESTAMPTZ DEFAULT NOW(),
  answered_at TIMESTAMPTZ,
  ended_at TIMESTAMPTZ,
  duration_seconds INT,
  end_reason VARCHAR(20)
);

CREATE INDEX IF NOT EXISTS idx_call_logs_initiator ON call_logs(initiator_id, started_at DESC);
CREATE INDEX IF NOT EXISTS idx_call_logs_recipient ON call_logs(recipient_id, started_at DESC);
CREATE INDEX IF NOT EXISTS idx_user_status_user ON user_status(user_id, expires_at);
