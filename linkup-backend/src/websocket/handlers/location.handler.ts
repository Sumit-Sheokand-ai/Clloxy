import { send, sendToUser, AuthenticatedWs, userSockets } from '../server';
import { query, execute, insertReturning } from '../../db/connection';
import { logger } from '../../config/logger';

interface LocationStartPayload {
  recipientId?: string;
  groupId?: string;
  latitude: number;
  longitude: number;
  durationMinutes: number; // 15, 60, or 480
}

interface LocationUpdatePayload {
  locationId: string;
  latitude: number;
  longitude: number;
}

interface LocationStopPayload {
  locationId: string;
}

export function registerLocationHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  if (type === 'location:start') {
    handleLocationStart(ws, payload as LocationStartPayload).catch((err) =>
      logger.error({ err }, 'location:start error'),
    );
  } else if (type === 'location:update') {
    handleLocationUpdate(ws, payload as LocationUpdatePayload).catch((err) =>
      logger.error({ err }, 'location:update error'),
    );
  } else if (type === 'location:stop') {
    handleLocationStop(ws, payload as LocationStopPayload).catch((err) =>
      logger.error({ err }, 'location:stop error'),
    );
  }
}

async function handleLocationStart(ws: AuthenticatedWs, p: LocationStartPayload): Promise<void> {
  if (!p.recipientId && !p.groupId) {
    send(ws, 'error', { message: 'recipientId or groupId required' });
    return;
  }

  const clampedMinutes = Math.min(Math.max(p.durationMinutes, 1), 480);
  const expiresAt = new Date(Date.now() + clampedMinutes * 60 * 1000);

  const locationId = await insertReturning(
    `INSERT INTO live_locations
       (sender_id, recipient_id, group_id, latitude, longitude, expires_at)
     VALUES ($1, $2, $3, $4, $5, $6)
     RETURNING id`,
    [
      ws.userId,
      p.recipientId ?? null,
      p.groupId ?? null,
      p.latitude,
      p.longitude,
      expiresAt,
    ],
  );

  const startPayload = {
    locationId,
    senderId: ws.userId,
    latitude: p.latitude,
    longitude: p.longitude,
    expiresAt: expiresAt.toISOString(),
  };

  if (p.recipientId) {
    sendToUser(p.recipientId, 'location:started', startPayload);
  } else if (p.groupId) {
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL AND user_id != $2`,
      [p.groupId, ws.userId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'location:started', startPayload);
    }
  }

  send(ws, 'location:start:ack', { locationId, expiresAt: expiresAt.toISOString() });
}

async function handleLocationUpdate(ws: AuthenticatedWs, p: LocationUpdatePayload): Promise<void> {
  const rows = await query<{ recipient_id: string | null; group_id: string | null }>(
    `UPDATE live_locations
     SET latitude = $1, longitude = $2, updated_at = NOW()
     WHERE id = $3 AND sender_id = $4 AND expires_at > NOW() AND ended_at IS NULL
     RETURNING recipient_id, group_id`,
    [p.latitude, p.longitude, p.locationId, ws.userId],
  );

  if (!rows.length) return; // expired or not found

  const updatePayload = {
    locationId: p.locationId,
    lat: p.latitude,
    lng: p.longitude,
  };

  if (rows[0].recipient_id) {
    sendToUser(rows[0].recipient_id, 'location:update', updatePayload);
  } else if (rows[0].group_id) {
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL AND user_id != $2`,
      [rows[0].group_id, ws.userId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'location:update', updatePayload);
    }
  }
}

async function handleLocationStop(ws: AuthenticatedWs, p: LocationStopPayload): Promise<void> {
  const rows = await query<{ recipient_id: string | null; group_id: string | null }>(
    `UPDATE live_locations
     SET ended_at = NOW()
     WHERE id = $1 AND sender_id = $2 AND ended_at IS NULL
     RETURNING recipient_id, group_id`,
    [p.locationId, ws.userId],
  );

  if (!rows.length) return;

  const stopPayload = { locationId: p.locationId, senderId: ws.userId };

  if (rows[0].recipient_id) {
    sendToUser(rows[0].recipient_id, 'location:stopped', stopPayload);
  } else if (rows[0].group_id) {
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL AND user_id != $2`,
      [rows[0].group_id, ws.userId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'location:stopped', stopPayload);
    }
  }

  send(ws, 'location:stop:ack', { locationId: p.locationId });
}
