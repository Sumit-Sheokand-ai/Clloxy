-- Migration 009: Communities, channels, group permissions

CREATE TABLE IF NOT EXISTS communities (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  name VARCHAR(100) NOT NULL,
  description TEXT,
  avatar_url TEXT,
  created_by UUID NOT NULL REFERENCES users(id),
  invite_token VARCHAR(32) UNIQUE,
  created_at TIMESTAMPTZ DEFAULT NOW(),
  updated_at TIMESTAMPTZ DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS community_members (
  community_id UUID NOT NULL REFERENCES communities(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  role VARCHAR(10) DEFAULT 'MEMBER',
  joined_at TIMESTAMPTZ DEFAULT NOW(),
  removed_at TIMESTAMPTZ,
  PRIMARY KEY (community_id, user_id)
);

CREATE TABLE IF NOT EXISTS community_groups (
  community_id UUID NOT NULL REFERENCES communities(id) ON DELETE CASCADE,
  group_id UUID NOT NULL REFERENCES groups_tbl(id) ON DELETE CASCADE,
  added_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (community_id, group_id)
);

CREATE TABLE IF NOT EXISTS channels (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  name VARCHAR(100) NOT NULL,
  description TEXT,
  avatar_url TEXT,
  owner_id UUID NOT NULL REFERENCES users(id),
  invite_token VARCHAR(32) UNIQUE,
  created_at TIMESTAMPTZ DEFAULT NOW(),
  updated_at TIMESTAMPTZ DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS channel_followers (
  channel_id UUID NOT NULL REFERENCES channels(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  followed_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (channel_id, user_id)
);

CREATE TABLE IF NOT EXISTS channel_posts (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  channel_id UUID NOT NULL REFERENCES channels(id) ON DELETE CASCADE,
  sender_id UUID NOT NULL REFERENCES users(id),
  ciphertext BYTEA NOT NULL,
  content_type VARCHAR(30) DEFAULT 'text',
  media_id UUID REFERENCES media_attachments(id),
  server_timestamp TIMESTAMPTZ DEFAULT NOW(),
  deleted_at TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS idx_channel_posts_channel
  ON channel_posts(channel_id, server_timestamp);

CREATE TABLE IF NOT EXISTS channel_post_reactions (
  post_id UUID NOT NULL REFERENCES channel_posts(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  emoji VARCHAR(10) NOT NULL,
  PRIMARY KEY (post_id, user_id)
);

ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS send_messages_restriction VARCHAR(10) DEFAULT 'ALL';
ALTER TABLE groups_tbl ADD COLUMN IF NOT EXISTS edit_info_restriction VARCHAR(10) DEFAULT 'ALL';
