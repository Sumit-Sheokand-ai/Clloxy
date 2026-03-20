import { getRedis } from '../../config/redis';
import { query } from '../../db/connection';
import { send, sendToUser, AuthenticatedWs } from '../server';
import { logger } from '../../config/logger';

interface TypingPayload {
  recipientId: string;
}

interface PresenceQueryPayload {
  userIds: string[];
}

export function registerPresenceHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  if (type === 'typing:start' || type === 'typing:stop') {
    handleTyping(ws, type, payload as TypingPayload);
  } else if (type === 'presence:query') {
    handlePresenceQuery(ws, payload as PresenceQueryPayload).catch((err) => {
      logger.error({ err }, 'presence:query error');
    });
  }
}

function handleTyping(ws: AuthenticatedWs, type: string, p: TypingPayload): void {
  // Pure relay — no DB write
  sendToUser(p.recipientId, 'typing:update', {
    senderId: ws.userId,
    isTyping: type === 'typing:start',
  });
}

async function handlePresenceQuery(ws: AuthenticatedWs, p: PresenceQueryPayload): Promise<void> {
  const redis = getRedis();
  const results = await Promise.all(
    p.userIds.map(async (userId) => {
      const online = redis ? (await redis.exists(`presence:${userId}`)) === 1 : false;
      if (online) return { userId, online: true, lastSeenAt: null };

      const rows = await query<{ last_seen_at: Date | null }>(
        `SELECT last_seen_at FROM users WHERE id = $1`,
        [userId],
      );
      return { userId, online: false, lastSeenAt: rows[0]?.last_seen_at ?? null };
    }),
  );

  send(ws, 'presence:result', results);
}
