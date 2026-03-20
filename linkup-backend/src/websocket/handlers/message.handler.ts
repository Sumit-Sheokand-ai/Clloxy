import { query, execute, insertReturning } from '../../db/connection';
import { pushService } from '../../services/push.service';
import { send, sendToUser, AuthenticatedWs, userSockets } from '../server';
import { getRedis } from '../../config/redis';
import { logger } from '../../config/logger';

// Signal Protocol ciphertext bounds:
// - Minimum: version byte (1) + MAC (8) + header (~20) + at least 1 byte content = ~32 bytes
// - Maximum: cap at 64 KB — encrypted Signal messages are never larger than this
const MIN_CIPHERTEXT_BYTES = 32;
const MAX_CIPHERTEXT_BYTES = 64 * 1024;

interface MessageSendPayload {
  recipientId: string;
  senderDeviceId: string;
  recipientDeviceId: string;
  ciphertext: string; // base64
  messageType: 'WHISPER' | 'PREKEY';
  clientMessageId?: string; // optional idempotency key (UUID) — prevents duplicate delivery on retry
}

interface MessageReadPayload {
  messageId: string;
}

interface ReactionPayload {
  messageId: string;
  emoji?: string;
}

export function registerMessageHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  if (type === 'message:send') {
    handleMessageSend(ws, payload as MessageSendPayload).catch((err) => {
      logger.error({ err }, 'message:send error');
      send(ws, 'message:error', { error: 'Failed to send message' });
    });
  } else if (type === 'message:read') {
    handleMessageRead(ws, payload as MessageReadPayload).catch((err) => {
      logger.error({ err }, 'message:read error');
    });
  } else if (type === 'reaction:add' || type === 'reaction:remove') {
    handleReaction(ws, type, payload as ReactionPayload).catch((err) => {
      logger.error({ err }, 'reaction error');
    });
  }
}

async function handleMessageSend(ws: AuthenticatedWs, p: MessageSendPayload): Promise<void> {
  // --- Ciphertext validation ---
  // Reject anything that can't possibly be a valid Signal ciphertext.
  // This catches clients accidentally sending plaintext or truncated data.
  let ciphertextBuf: Buffer;
  try {
    ciphertextBuf = Buffer.from(p.ciphertext, 'base64');
  } catch {
    send(ws, 'message:error', { error: 'Invalid ciphertext encoding' });
    return;
  }
  if (ciphertextBuf.length < MIN_CIPHERTEXT_BYTES || ciphertextBuf.length > MAX_CIPHERTEXT_BYTES) {
    send(ws, 'message:error', {
      error: `Ciphertext must be between ${MIN_CIPHERTEXT_BYTES} and ${MAX_CIPHERTEXT_BYTES} bytes`,
    });
    return;
  }

  // --- Idempotency check ---
  // If the client supplies a clientMessageId (UUID), deduplicate against Redis (24h TTL).
  // This prevents double-insertion on network retry without requiring the client to track state.
  if (p.clientMessageId) {
    const redis = getRedis();
    if (redis) {
      const dedupeKey = `msgdedup:${ws.userId}:${p.clientMessageId}`;
      const set = await redis.set(dedupeKey, '1', { ex: 86400, nx: true });
      if (set === null) {
        // Already processed — return idempotent ack (no duplicate stored)
        send(ws, 'message:ack', { duplicate: true });
        return;
      }
    }
  }

  // Check if sender is blocked by recipient before storing anything
  const blocks = await query<{ id: string }>(
    `SELECT id FROM user_blocks WHERE blocker_id = $1 AND blocked_id = $2`,
    [p.recipientId, ws.userId],
  );
  if (blocks.length) {
    send(ws, 'message:blocked', { recipientId: p.recipientId });
    return;
  }

  const serverTimestamp = new Date();

  const messageId = await insertReturning(
    `INSERT INTO messages
       (sender_id, recipient_id, sender_device_id, recipient_device_id,
        ciphertext, message_type, server_timestamp)
     VALUES ($1, $2, $3, $4, $5, $6, $7)
     RETURNING id`,
    [
      ws.userId, p.recipientId, p.senderDeviceId, p.recipientDeviceId,
      Buffer.from(p.ciphertext, 'base64'), p.messageType, serverTimestamp,
    ],
  );

  send(ws, 'message:ack', { messageId, serverTimestamp });

  const recipientOnline = userSockets.has(p.recipientId);
  if (recipientOnline) {
    sendToUser(p.recipientId, 'message:deliver', {
      messageId,
      senderId: ws.userId,
      senderDeviceId: p.senderDeviceId,
      ciphertext: p.ciphertext,
      messageType: p.messageType,
      serverTimestamp,
    });

    await execute(
      `UPDATE messages SET delivered_at = NOW() WHERE id = $1`, [messageId],
    );
  } else {
    await pushService.sendNewMessagePush(p.recipientId);
  }

  const pkRows = await query<{ cnt: string }>(
    `SELECT COUNT(*) AS cnt FROM one_time_pre_keys WHERE device_id = $1 AND used_at IS NULL`,
    [p.senderDeviceId],
  );
  const count = parseInt(pkRows[0]?.cnt ?? '0', 10);
  if (count < 10) {
    send(ws, 'prekeys:low', { count });
  }
}

async function handleMessageRead(ws: AuthenticatedWs, p: MessageReadPayload): Promise<void> {
  // Only the recipient can mark as read
  const rows = await query<{ sender_id: string; read_at: Date }>(
    `UPDATE messages
     SET read_at = NOW()
     WHERE id = $1 AND recipient_id = $2 AND read_at IS NULL
     RETURNING sender_id, read_at`,
    [p.messageId, ws.userId],
  );

  if (rows.length) {
    sendToUser(rows[0].sender_id, 'message:read:ack', {
      messageId: p.messageId,
      readAt: rows[0].read_at,
    });
  }
}

async function handleReaction(
  ws: AuthenticatedWs,
  type: string,
  p: ReactionPayload,
): Promise<void> {
  const msgRows = await query<{ sender_id: string }>(
    `SELECT sender_id FROM messages WHERE id = $1`,
    [p.messageId],
  );
  if (!msgRows.length) return;

  const senderId = msgRows[0].sender_id;

  if (type === 'reaction:add' && p.emoji) {
    await execute(
      `INSERT INTO message_reactions (message_id, user_id, emoji)
       VALUES ($1, $2, $3)
       ON CONFLICT (message_id, user_id) DO UPDATE SET emoji = EXCLUDED.emoji`,
      [p.messageId, ws.userId, p.emoji],
    );
    sendToUser(senderId, 'reaction:update', {
      messageId: p.messageId,
      userId: ws.userId,
      emoji: p.emoji,
      action: 'add',
    });
  } else if (type === 'reaction:remove') {
    await execute(
      `DELETE FROM message_reactions WHERE message_id = $1 AND user_id = $2`,
      [p.messageId, ws.userId],
    );
    sendToUser(senderId, 'reaction:update', {
      messageId: p.messageId,
      userId: ws.userId,
      emoji: null,
      action: 'remove',
    });
  }
}
