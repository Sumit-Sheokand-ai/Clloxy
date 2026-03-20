-- WebSocket authentication tickets (one-time use, 30-second expiry)
-- Clients call POST /api/ws/ticket to get a ticket, then pass it as
-- the Sec-WebSocket-Protocol header when opening the WS connection.
-- This prevents JWTs from appearing in Railway logs / proxy access logs.

CREATE TABLE IF NOT EXISTS ws_tickets (
  id         UUID DEFAULT gen_random_uuid() PRIMARY KEY,
  user_id    UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  device_id  UUID NOT NULL,
  expires_at TIMESTAMPTZ NOT NULL DEFAULT NOW() + INTERVAL '30 seconds',
  used_at    TIMESTAMPTZ
);

-- Only index unused tickets (the common lookup path)
CREATE INDEX IF NOT EXISTS idx_ws_tickets ON ws_tickets(id) WHERE used_at IS NULL;

-- Cleanup old tickets automatically (run periodically or rely on pg_cron)
-- DELETE FROM ws_tickets WHERE expires_at < NOW() - INTERVAL '1 hour';
