-- Migration 008: Status reactions and live location sharing

CREATE TABLE IF NOT EXISTS status_reactions (
  status_id UUID NOT NULL REFERENCES user_status(id) ON DELETE CASCADE,
  reactor_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  emoji VARCHAR(10) NOT NULL,
  reacted_at TIMESTAMPTZ DEFAULT NOW(),
  PRIMARY KEY (status_id, reactor_id)
);

CREATE TABLE IF NOT EXISTS live_locations (
  id UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  sender_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  recipient_id UUID REFERENCES users(id),
  group_id UUID REFERENCES groups_tbl(id),
  latitude DOUBLE PRECISION NOT NULL,
  longitude DOUBLE PRECISION NOT NULL,
  started_at TIMESTAMPTZ DEFAULT NOW(),
  expires_at TIMESTAMPTZ NOT NULL,
  ended_at TIMESTAMPTZ,
  updated_at TIMESTAMPTZ DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_live_locations_active
  ON live_locations(sender_id, expires_at) WHERE ended_at IS NULL;
