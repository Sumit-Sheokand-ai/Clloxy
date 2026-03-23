import { query, execute, insertReturning } from '../../db/connection';
import { pushService } from '../../services/push.service';
import { send, sendToUser, AuthenticatedWs, userSockets } from '../server';
import { getRedis } from '../../config/redis';
import { logger } from '../../config/logger';
import { canEditMessage } from './message-edit.util';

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
  clientMessageId?: string;
  replyToMessageId?: string;
  mediaId?: string;
  contentType?: string;
  expiresAt?: string;
}

interface GroupMessageSendPayload {
  groupId: string;
  senderDeviceId: string;
  ciphertext: string; // base64 — group sender key encrypted
  clientMessageId?: string;
  replyToMessageId?: string;
  mediaId?: string;
  contentType?: string;
  mentions?: string[]; // array of user IDs
}

interface MessageReadPayload {
  messageId: string;
}

interface MessageEditPayload {
  messageId: string;
  newCiphertext: string; // base64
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
  } else if (type === 'group:message:send') {
    handleGroupMessageSend(ws, payload as GroupMessageSendPayload).catch((err) => {
      logger.error({ err }, 'group:message:send error');
      send(ws, 'message:error', { error: 'Failed to send group message' });
    });
  } else if (type === 'message:read') {
    handleMessageRead(ws, payload as MessageReadPayload).catch((err) => {
      logger.error({ err }, 'message:read error');
    });
  } else if (type === 'message:edit') {
    handleMessageEdit(ws, payload as MessageEditPayload).catch((err) => {
      logger.error({ err }, 'message:edit error');
    });
  } else if (type === 'reaction:add' || type === 'reaction:remove') {
    handleReaction(ws, type, payload as ReactionPayload).catch((err) => {
      logger.error({ err }, 'reaction error');
    });
  }
}

async function handleMessageSend(ws: AuthenticatedWs, p: MessageSendPayload): Promise<void> {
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

  if (p.clientMessageId) {
    const redis = getRedis();
    if (redis) {
      const dedupeKey = `msgdedup:${ws.userId}:${p.clientMessageId}`;
      const set = await redis.set(dedupeKey, '1', { ex: 86400, nx: true });
      if (set === null) {
        send(ws, 'message:ack', { duplicate: true });
        return;
      }
    }
  }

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
        ciphertext, message_type, server_timestamp,
        reply_to_message_id, media_id, content_type, expires_at)
     VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)
     RETURNING id`,
    [
      ws.userId, p.recipientId, p.senderDeviceId, p.recipientDeviceId,
      Buffer.from(p.ciphertext, 'base64'), p.messageType, serverTimestamp,
      p.replyToMessageId ?? null, p.mediaId ?? null,
      p.contentType ?? 'text', p.expiresAt ? new Date(p.expiresAt) : null,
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
      replyToMessageId: p.replyToMessageId,
      mediaId: p.mediaId,
      contentType: p.contentType ?? 'text',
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

async function handleGroupMessageSend(ws: AuthenticatedWs, p: GroupMessageSendPayload): Promise<void> {
  // Verify caller is an active group member and fetch their role
  const membership = await query<{ user_id: string; role: string }>(
    `SELECT gm.user_id, gm.role FROM group_members gm
     WHERE gm.group_id = $1 AND gm.user_id = $2 AND gm.removed_at IS NULL`,
    [p.groupId, ws.userId],
  );
  if (!membership.length) {
    send(ws, 'message:error', { error: 'Not a member of this group' });
    return;
  }

  // Phase 4: Enforce send_messages_restriction
  const groupRows = await query<{ send_messages_restriction: string }>(
    `SELECT send_messages_restriction FROM groups_tbl WHERE id = $1`,
    [p.groupId],
  );
  if (groupRows.length && groupRows[0].send_messages_restriction === 'ADMINS_ONLY') {
    const isAdmin = membership[0].role === 'ADMIN' || membership[0].role === 'OWNER';
    if (!isAdmin) {
      send(ws, 'message:error', { error: 'Only admins can send messages in this group' });
      return;
    }
  }

  let ciphertextBuf: Buffer;
  try {
    ciphertextBuf = Buffer.from(p.ciphertext, 'base64');
  } catch {
    send(ws, 'message:error', { error: 'Invalid ciphertext encoding' });
    return;
  }
  if (ciphertextBuf.length < MIN_CIPHERTEXT_BYTES || ciphertextBuf.length > MAX_CIPHERTEXT_BYTES) {
    send(ws, 'message:error', { error: 'Ciphertext out of bounds' });
    return;
  }

  if (p.clientMessageId) {
    const redis = getRedis();
    if (redis) {
      const dedupeKey = `grpmsgdedup:${ws.userId}:${p.clientMessageId}`;
      const set = await redis.set(dedupeKey, '1', { ex: 86400, nx: true });
      if (set === null) {
        send(ws, 'message:ack', { duplicate: true });
        return;
      }
    }
  }

  const serverTimestamp = new Date();

  // Store group message (no recipient_id — group fanout tracked by group_id)
  const messageId = await insertReturning(
    `INSERT INTO messages
       (sender_id, sender_device_id, group_id, ciphertext, message_type,
        server_timestamp, reply_to_message_id, media_id, content_type, mentions)
     VALUES ($1, $2, $3, $4, 'GROUP', $5, $6, $7, $8, $9)
     RETURNING id`,
    [
      ws.userId, p.senderDeviceId, p.groupId,
      Buffer.from(p.ciphertext, 'base64'), serverTimestamp,
      p.replyToMessageId ?? null, p.mediaId ?? null,
      p.contentType ?? 'text',
      p.mentions && p.mentions.length > 0 ? p.mentions : null,
    ],
  );

  send(ws, 'message:ack', { messageId, serverTimestamp });

  // Fan-out to all active group members
  const members = await query<{ user_id: string; display_name: string }>(
    `SELECT gm.user_id, u.display_name
     FROM group_members gm
     JOIN users u ON u.id = gm.user_id
     WHERE gm.group_id = $1 AND gm.removed_at IS NULL AND gm.user_id != $2`,
    [p.groupId, ws.userId],
  );

  const deliverPayload = {
    messageId,
    groupId: p.groupId,
    senderId: ws.userId,
    senderDeviceId: p.senderDeviceId,
    ciphertext: p.ciphertext,
    serverTimestamp,
    replyToMessageId: p.replyToMessageId,
    mediaId: p.mediaId,
    contentType: p.contentType ?? 'text',
    mentions: p.mentions,
  };

  for (const member of members) {
    if (userSockets.has(member.user_id)) {
      sendToUser(member.user_id, 'group:message:deliver', deliverPayload);
    } else {
      // Send push to offline members
      await pushService.sendNewMessagePush(member.user_id);
    }
  }

  // Handle @mentions — send targeted push with mention context
  if (p.mentions && p.mentions.length > 0) {
    for (const mentionedUserId of p.mentions) {
      if (!userSockets.has(mentionedUserId)) {
        await pushService.sendNewMessagePush(mentionedUserId);
      }
    }
  }
}

async function handleMessageRead(ws: AuthenticatedWs, p: MessageReadPayload): Promise<void> {
  const rows = await query<{ sender_id: string; read_at: Date; view_once: boolean }>(
    `UPDATE messages
     SET read_at = NOW()
     WHERE id = $1 AND recipient_id = $2 AND read_at IS NULL
     RETURNING sender_id, read_at, view_once`,
    [p.messageId, ws.userId],
  );

  if (rows.length) {
    // Phase 10: only send read:ack if reader has read_receipts_enabled
    const readerRows = await query<{ read_receipts_enabled: boolean }>(
      `SELECT read_receipts_enabled FROM users WHERE id = $1`,
      [ws.userId],
    );
    const readReceiptsEnabled = readerRows.length === 0 || readerRows[0].read_receipts_enabled;
    if (readReceiptsEnabled) {
      sendToUser(rows[0].sender_id, 'message:read:ack', {
        messageId: p.messageId,
        readAt: rows[0].read_at,
      });
    }

    // View-once: auto-delete after read
    if (rows[0].view_once) {
      await execute(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1 WHERE id = $2`,
        [ws.userId, p.messageId],
      );
      sendToUser(rows[0].sender_id, 'message:deleted', {
        messageId: p.messageId,
        deletedBy: ws.userId,
        reason: 'view_once',
      });
    }
  }
}

async function handleMessageEdit(ws: AuthenticatedWs, p: MessageEditPayload): Promise<void> {
  // Only original sender, within 15 minutes
  const rows = await query<{ recipient_id: string; group_id: string | null; server_timestamp: Date }>(
    `SELECT recipient_id, group_id, server_timestamp FROM messages
     WHERE id = $1 AND sender_id = $2 AND deleted_at IS NULL`,
    [p.messageId, ws.userId],
  );

  if (!rows.length) return;

  if (!canEditMessage(rows[0].server_timestamp)) {
    send(ws, 'message:error', { error: 'Edit window expired (15 minutes)' });
    return;
  }

  let newCiphertextBuf: Buffer;
  try {
    newCiphertextBuf = Buffer.from(p.newCiphertext, 'base64');
  } catch {
    send(ws, 'message:error', { error: 'Invalid ciphertext encoding' });
    return;
  }

  await execute(
    `UPDATE messages SET ciphertext = $1, edited_at = NOW() WHERE id = $2`,
    [newCiphertextBuf, p.messageId],
  );

  const editPayload = {
    messageId: p.messageId,
    newCiphertext: p.newCiphertext,
    editedAt: new Date(),
  };

  if (rows[0].group_id) {
    // Fan-out edit to group members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members
       WHERE group_id = $1 AND removed_at IS NULL AND user_id != $2`,
      [rows[0].group_id, ws.userId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'message:edited', editPayload);
    }
  } else if (rows[0].recipient_id) {
    sendToUser(rows[0].recipient_id, 'message:edited', editPayload);
  }

  send(ws, 'message:edit:ack', { messageId: p.messageId });
}

async function handleReaction(
  ws: AuthenticatedWs,
  type: string,
  p: ReactionPayload,
): Promise<void> {
  const msgRows = await query<{ sender_id: string; group_id: string | null }>(
    `SELECT sender_id, group_id FROM messages WHERE id = $1`,
    [p.messageId],
  );
  if (!msgRows.length) return;

  const senderId = msgRows[0].sender_id;
  const groupId = msgRows[0].group_id;

  if (type === 'reaction:add' && p.emoji) {
    await execute(
      `INSERT INTO message_reactions (message_id, user_id, emoji)
       VALUES ($1, $2, $3)
       ON CONFLICT (message_id, user_id) DO UPDATE SET emoji = EXCLUDED.emoji`,
      [p.messageId, ws.userId, p.emoji],
    );
    const reactionPayload = {
      messageId: p.messageId,
      userId: ws.userId,
      emoji: p.emoji,
      action: 'add',
    };
    if (groupId) {
      const members = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
        [groupId],
      );
      for (const m of members) sendToUser(m.user_id, 'reaction:update', reactionPayload);
    } else {
      sendToUser(senderId, 'reaction:update', reactionPayload);
    }
  } else if (type === 'reaction:remove') {
    await execute(
      `DELETE FROM message_reactions WHERE message_id = $1 AND user_id = $2`,
      [p.messageId, ws.userId],
    );
    const reactionPayload = {
      messageId: p.messageId,
      userId: ws.userId,
      emoji: null,
      action: 'remove',
    };
    if (groupId) {
      const members = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
        [groupId],
      );
      for (const m of members) sendToUser(m.user_id, 'reaction:update', reactionPayload);
    } else {
      sendToUser(senderId, 'reaction:update', reactionPayload);
    }
  }
}
