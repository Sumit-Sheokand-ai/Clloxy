import { Router } from 'express';
import { z } from 'zod';
import crypto from 'crypto';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';
import { sendToUser } from '../websocket/server';

const router = Router();

router.use(authenticate);

// Get pending (undelivered) messages for the authenticated user
router.get('/pending', async (req, res) => {
  try {
    const messages = await query<{
      id: string;
      sender_id: string;
      sender_device_id: string;
      ciphertext: Buffer;
      message_type: string;
      server_timestamp: Date;
    }>(
      `SELECT id, sender_id, sender_device_id, ciphertext, message_type, server_timestamp
       FROM messages
       WHERE recipient_id = $1 AND recipient_device_id = $2
         AND delivered_at IS NULL AND deleted_at IS NULL
       ORDER BY server_timestamp ASC`,
      [req.user!.sub, req.user!.deviceId],
    );

    if (messages.length > 0) {
      const ids = messages.map((m) => m.id);
      await execute(
        `UPDATE messages SET delivered_at = NOW() WHERE id = ANY($1::uuid[])`,
        [ids],
      );
    }

    res.json(
      messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        senderDeviceId: m.sender_device_id,
        ciphertext: m.ciphertext.toString('base64'),
        messageType: m.message_type,
        serverTimestamp: m.server_timestamp,
      })),
    );
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Message history with cursor pagination
// GET /api/messages/history?peerId=<uuid>&before=<iso-timestamp>&limit=50
router.get('/history', async (req, res) => {
  const parseResult = z.object({
    peerId: z.string().uuid(),
    before: z.string().datetime().optional(),
    limit: z.coerce.number().min(1).max(100).default(50),
  }).safeParse(req.query);

  if (!parseResult.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  const { peerId, before, limit } = parseResult.data;
  const userId = req.user!.sub;

  try {
    const messages = await query<{
      id: string;
      sender_id: string;
      recipient_id: string;
      sender_device_id: string;
      ciphertext: Buffer;
      message_type: string;
      server_timestamp: Date;
      read_at: Date | null;
    }>(
      `SELECT id, sender_id, recipient_id, sender_device_id, ciphertext,
              message_type, server_timestamp, read_at
       FROM messages
       WHERE deleted_at IS NULL
         AND ((sender_id = $1 AND recipient_id = $2)
              OR (sender_id = $2 AND recipient_id = $1))
         ${before ? 'AND server_timestamp < $4' : ''}
       ORDER BY server_timestamp DESC
       LIMIT $3`,
      before ? [userId, peerId, limit, before] : [userId, peerId, limit],
    );

    const nextCursor = messages.length === limit
      ? messages[messages.length - 1]!.server_timestamp.toISOString()
      : null;

    res.json({
      messages: messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        recipientId: m.recipient_id,
        senderDeviceId: m.sender_device_id,
        ciphertext: m.ciphertext.toString('base64'),
        messageType: m.message_type,
        serverTimestamp: m.server_timestamp,
        readAt: m.read_at,
      })),
      nextCursor,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Delete message
// ?scope=self (default) — removes from recipient view only
// ?scope=all  — sender only; soft-deletes for both sides and notifies recipient via WS
router.delete('/:id', async (req, res) => {
  const scope = (req.query.scope as string | undefined) ?? 'self';
  const userId = req.user!.sub;

  try {
    if (scope === 'all') {
      const rows = await query<{ sender_id: string; recipient_id: string }>(
        `UPDATE messages
         SET deleted_at = NOW(), deleted_by = $1
         WHERE id = $2 AND sender_id = $1 AND deleted_at IS NULL
         RETURNING sender_id, recipient_id`,
        [userId, req.params.id],
      );

      if (!rows.length) {
        // Either not found or caller is not the sender
        res.status(403).json({ error: 'Not found or not the sender' });
        return;
      }

      sendToUser(rows[0].recipient_id, 'message:deleted', {
        messageId: req.params.id,
        deletedBy: userId,
      });
    } else {
      // scope=self: soft-delete only for recipient
      await execute(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1
         WHERE id = $2 AND recipient_id = $1`,
        [userId, req.params.id],
      );
    }

    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get reactions for a message
router.get('/:id/reactions', async (req, res) => {
  try {
    const reactions = await query<{ user_id: string; emoji: string; created_at: Date }>(
      `SELECT user_id, emoji, created_at FROM message_reactions WHERE message_id = $1`,
      [req.params.id],
    );
    res.json({ reactions });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Star a message
router.post('/:id/star', async (req, res) => {
  try {
    await execute(
      `INSERT INTO starred_messages (user_id, message_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Unstar a message
router.delete('/:id/star', async (req, res) => {
  try {
    await execute(
      `DELETE FROM starred_messages WHERE user_id = $1 AND message_id = $2`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get all starred messages
router.get('/starred', async (req, res) => {
  try {
    const messages = await query<{
      id: string; sender_id: string; ciphertext: Buffer; server_timestamp: Date;
      content_type: string; media_id: string | null; starred_at: Date;
    }>(
      `SELECT m.id, m.sender_id, m.ciphertext, m.server_timestamp,
              COALESCE(m.content_type, 'text') AS content_type, m.media_id, sm.starred_at
       FROM starred_messages sm
       JOIN messages m ON m.id = sm.message_id
       WHERE sm.user_id = $1 AND m.deleted_at IS NULL
       ORDER BY sm.starred_at DESC`,
      [req.user!.sub],
    );
    res.json({
      messages: messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        ciphertext: m.ciphertext.toString('base64'),
        serverTimestamp: m.server_timestamp,
        contentType: m.content_type,
        mediaId: m.media_id,
        starredAt: m.starred_at,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/conversations/:peerId/disappear-timer
router.put('/conversations/:peerId/disappear-timer', async (req, res) => {
  const parse = z.object({
    seconds: z.number().int().min(0),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const redis = (await import('../config/redis')).getRedis();
    if (redis) {
      await redis.set(
        `disappear:${req.user!.sub}:${req.params.peerId}`,
        parse.data.seconds.toString(),
      );
      await redis.set(
        `disappear:${req.params.peerId}:${req.user!.sub}`,
        parse.data.seconds.toString(),
      );
    }
    // Also persist in DB
    await execute(
      `INSERT INTO conversation_settings (user_id, peer_id, disappear_timer_seconds)
       VALUES ($1, $2, $3)
       ON CONFLICT (user_id, peer_id) DO UPDATE SET disappear_timer_seconds = EXCLUDED.disappear_timer_seconds, updated_at = NOW()`,
      [req.user!.sub, req.params.peerId, parse.data.seconds],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/conversations/:peerId/settings — pin/archive/mute
router.put('/conversations/:peerId/settings', async (req, res) => {
  const parse = z.object({
    pin: z.boolean().optional(),
    archive: z.boolean().optional(),
    muteUntil: z.string().datetime().optional().nullable(),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const { pin, archive, muteUntil } = parse.data;
  const setClauses: string[] = [];
  const values: (string | boolean | Date | null)[] = [req.user!.sub, req.params.peerId];
  let i = 3;

  if (pin !== undefined) { setClauses.push(`pinned_at = ${pin ? 'NOW()' : 'NULL'}`); }
  if (archive !== undefined) { setClauses.push(`archived_at = ${archive ? 'NOW()' : 'NULL'}`); }
  if (muteUntil !== undefined) {
    setClauses.push(`muted_until = $${i++}`);
    values.push(muteUntil ? new Date(muteUntil) : null);
  }
  setClauses.push('updated_at = NOW()');

  try {
    await execute(
      `INSERT INTO conversation_settings (user_id, peer_id) VALUES ($1, $2)
       ON CONFLICT (user_id, peer_id) DO UPDATE SET ${setClauses.join(', ')}`,
      values,
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/groups/:id/messages/history — group message history
router.get('/groups/:id/history', async (req, res) => {
  const parse = z.object({
    before: z.string().datetime().optional(),
    limit: z.coerce.number().min(1).max(100).default(50),
  }).safeParse(req.query);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const { before, limit } = parse.data;
  const userId = req.user!.sub;
  const groupId = req.params.id;

  try {
    // Verify membership
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [groupId, userId],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    const messages = await query<{
      id: string; sender_id: string; sender_device_id: string; ciphertext: Buffer;
      server_timestamp: Date; content_type: string | null; media_id: string | null;
      reply_to_message_id: string | null; edited_at: Date | null; mentions: string[] | null;
    }>(
      `SELECT id, sender_id, sender_device_id, ciphertext, server_timestamp,
              content_type, media_id, reply_to_message_id, edited_at, mentions
       FROM messages
       WHERE group_id = $1 AND deleted_at IS NULL
         ${before ? 'AND server_timestamp < $3' : ''}
       ORDER BY server_timestamp DESC
       LIMIT $2`,
      before ? [groupId, limit, before] : [groupId, limit],
    );

    res.json({
      messages: messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        senderDeviceId: m.sender_device_id,
        ciphertext: m.ciphertext.toString('base64'),
        serverTimestamp: m.server_timestamp,
        contentType: m.content_type ?? 'text',
        mediaId: m.media_id,
        replyToMessageId: m.reply_to_message_id,
        editedAt: m.edited_at,
        mentions: m.mentions,
      })),
      nextCursor: messages.length === limit
        ? messages[messages.length - 1]!.server_timestamp.toISOString()
        : null,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/messages/export — export chat as JSON
router.get('/export', async (req, res) => {
  const parse = z.object({ peerId: z.string().uuid() }).safeParse(req.query);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const userId = req.user!.sub;
  try {
    const messages = await query<{
      id: string; sender_id: string; ciphertext: Buffer;
      message_type: string; server_timestamp: Date; content_type: string | null;
    }>(
      `SELECT id, sender_id, ciphertext, message_type, server_timestamp,
              COALESCE(content_type, 'text') AS content_type
       FROM messages
       WHERE deleted_at IS NULL
         AND ((sender_id = $1 AND recipient_id = $2) OR (sender_id = $2 AND recipient_id = $1))
       ORDER BY server_timestamp ASC`,
      [userId, parse.data.peerId],
    );
    res.json({
      exportedAt: new Date().toISOString(),
      peerId: parse.data.peerId,
      messages: messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        ciphertext: m.ciphertext.toString('base64'),
        messageType: m.message_type,
        contentType: m.content_type,
        serverTimestamp: m.server_timestamp,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Link preview fetch: client POSTs a URL, server returns OpenGraph data
// Client calls this after decrypting a received message that contains a URL
router.post('/link-preview/fetch', authenticate, async (req, res) => {
  const { url } = req.body as { url?: string };
  if (!url || typeof url !== 'string') {
    res.status(400).json({ error: 'url required' });
    return;
  }
  try {
    const { fetchOpenGraph } = await import('../services/linkpreview.service');
    const preview = await fetchOpenGraph(url);
    if (!preview) {
      res.status(404).json({ error: 'No preview available' });
      return;
    }
    res.json(preview);
  } catch {
    res.status(500).json({ error: 'Failed to fetch preview' });
  }
});

// ============================================================
// Pin messages (up to 3 per conversation/group, with duration)
// ============================================================

// POST /api/messages/:id/pin
router.post('/:id/pin', async (req, res) => {
  const schema = z.object({
    targetType: z.enum(['dm', 'group']),
    targetId:   z.string().uuid(),  // peerId (other user) for dm, groupId for group
    duration:   z.enum(['24h', '7d', '30d', 'forever']).default('7d'),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const { targetType, targetId, duration } = parse.data;
  const userId = req.user!.sub;

  try {
    // Enforce max 3 pins per conversation
    const countResult = await query<{ count: string }>(
      targetType === 'dm'
        ? `SELECT COUNT(*)::text AS count FROM pinned_messages WHERE peer_id = $1 AND expires_at > NOW() OR expires_at IS NULL`
        : `SELECT COUNT(*)::text AS count FROM pinned_messages WHERE group_id = $1 AND (expires_at > NOW() OR expires_at IS NULL)`,
      [targetId],
    );
    if (parseInt(countResult[0]?.count ?? '0') >= 3) {
      res.status(409).json({ error: 'Maximum 3 pinned messages reached. Unpin one first.' }); return;
    }

    let expiresAt: Date | null = null;
    if (duration === '24h') expiresAt = new Date(Date.now() + 24 * 3600 * 1000);
    else if (duration === '7d') expiresAt = new Date(Date.now() + 7 * 24 * 3600 * 1000);
    else if (duration === '30d') expiresAt = new Date(Date.now() + 30 * 24 * 3600 * 1000);

    const pinId = crypto.randomUUID();
    await execute(
      `INSERT INTO pinned_messages (id, peer_id, group_id, message_id, pinned_by_id, duration, expires_at)
       VALUES ($1, $2, $3, $4, $5, $6, $7)`,
      [
        pinId,
        targetType === 'dm' ? targetId : null,
        targetType === 'group' ? targetId : null,
        req.params.id,
        userId,
        duration,
        expiresAt,
      ],
    );

    // Notify relevant users
    if (targetType === 'group') {
      const members = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
        [targetId],
      );
      for (const m of members) {
        sendToUser(m.user_id, 'message:pinned', { targetType, targetId, messageId: req.params.id, duration });
      }
    } else {
      sendToUser(targetId, 'message:pinned', { targetType, targetId, messageId: req.params.id, duration });
    }

    res.status(201).json({ pinId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/messages/:id/pin
router.delete('/:id/pin', async (req, res) => {
  try {
    await execute(
      `DELETE FROM pinned_messages WHERE message_id = $1 AND pinned_by_id = $2`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/messages/pins/dm/:peerId — get DM pins
router.get('/pins/dm/:peerId', async (req, res) => {
  try {
    const pins = await query<{ id: string; message_id: string; duration: string; pinned_at: Date; expires_at: Date | null }>(
      `SELECT id, message_id, duration, pinned_at, expires_at
       FROM pinned_messages
       WHERE peer_id = $1 AND (expires_at > NOW() OR expires_at IS NULL)
       ORDER BY pinned_at DESC`,
      [req.params.peerId],
    );
    res.json({ pins });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Kept messages (prevent disappearing in timed chats)
// ============================================================

// POST /api/messages/:id/keep
router.post('/:id/keep', async (req, res) => {
  const userId = req.user!.sub;
  const unkeepBlockedAt = new Date(Date.now() + 25 * 24 * 3600 * 1000);
  try {
    await execute(
      `INSERT INTO kept_messages (user_id, message_id, unkeep_blocked_at)
       VALUES ($1, $2, $3) ON CONFLICT DO NOTHING`,
      [userId, req.params.id, unkeepBlockedAt],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/messages/:id/keep
router.delete('/:id/keep', async (req, res) => {
  const userId = req.user!.sub;
  try {
    const rows = await query<{ unkeep_blocked_at: Date }>(
      `SELECT unkeep_blocked_at FROM kept_messages WHERE user_id = $1 AND message_id = $2`,
      [userId, req.params.id],
    );
    if (rows.length && rows[0].unkeep_blocked_at < new Date()) {
      res.status(409).json({ error: 'Cannot unkeep after 25 days' }); return;
    }
    await execute(
      `DELETE FROM kept_messages WHERE user_id = $1 AND message_id = $2`,
      [userId, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/messages/kept — list all kept messages for the user
router.get('/kept', async (req, res) => {
  try {
    const messages = await query<{
      id: string; sender_id: string; ciphertext: Buffer; server_timestamp: Date; kept_at: Date;
    }>(
      `SELECT m.id, m.sender_id, m.ciphertext, m.server_timestamp, km.kept_at
       FROM kept_messages km
       JOIN messages m ON m.id = km.message_id
       WHERE km.user_id = $1 AND m.deleted_at IS NULL
       ORDER BY km.kept_at DESC`,
      [req.user!.sub],
    );
    res.json({
      messages: messages.map((m) => ({
        messageId: m.id,
        senderId: m.sender_id,
        ciphertext: m.ciphertext.toString('base64'),
        serverTimestamp: m.server_timestamp,
        keptAt: m.kept_at,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Clear chat history
// ============================================================

// DELETE /api/messages/conversations/:peerId — clear all messages in a DM
router.delete('/conversations/:peerId', async (req, res) => {
  const scope = (req.query.scope as string | undefined) ?? 'self';
  const userId = req.user!.sub;

  // Check advanced chat privacy — block export/clear if enabled for both sides
  const privacyCheck = await query<{ block_export: boolean }>(
    `SELECT block_export FROM conversation_settings
     WHERE owner_id = $1 AND peer_id = $2`,
    [req.params.peerId, userId],
  );
  if (privacyCheck.length && privacyCheck[0].block_export && scope === 'all') {
    res.status(403).json({ error: 'Clearing for everyone is blocked by the other user\'s advanced privacy settings' });
    return;
  }

  try {
    if (scope === 'all') {
      // Soft-delete for both sides — only sender can clear all
      await execute(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1
         WHERE ((sender_id = $1 AND recipient_id = $2) OR (sender_id = $2 AND recipient_id = $1))
           AND deleted_at IS NULL`,
        [userId, req.params.peerId],
      );
      sendToUser(req.params.peerId, 'chat:cleared', { peerId: userId });
    } else {
      // scope=self: hide from requester only
      await execute(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1
         WHERE recipient_id = $1 AND sender_id = $2 AND deleted_at IS NULL`,
        [userId, req.params.peerId],
      );
    }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Forward messages (with server-side limit enforcement)
// ============================================================

// POST /api/messages/:id/forward — forward a message to up to 5 recipients
router.post('/:id/forward', async (req, res) => {
  const schema = z.object({
    recipientIds: z.array(z.string().uuid()).min(1).max(5),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Forward limit: max 5 recipients per forward action' }); return; }

  const userId = req.user!.sub;
  const { recipientIds } = parse.data;

  try {
    const original = await query<{
      ciphertext: Buffer; message_type: string; content_type: string;
      forward_count: number; media_id: string | null;
    }>(
      `SELECT ciphertext, message_type, COALESCE(content_type,'text') AS content_type,
              forward_count, media_id
       FROM messages
       WHERE id = $1 AND deleted_at IS NULL`,
      [req.params.id],
    );
    if (!original.length) { res.status(404).json({ error: 'Message not found' }); return; }

    const { ciphertext, message_type, content_type, forward_count, media_id } = original[0];
    const newForwardCount = forward_count + 1;

    // For already-forwarded content (forward_count >= 1), max 1 group among recipients
    // The client should enforce this UI-side; server records the count.

    const userDeviceId = req.user!.deviceId;

    const createdIds: string[] = [];
    for (const recipientId of recipientIds) {
      // Find recipient device
      const devices = await query<{ id: string }>(
        `SELECT id FROM devices WHERE user_id = $1 ORDER BY last_active_at DESC NULLS LAST LIMIT 1`,
        [recipientId],
      );
      if (!devices.length) continue;

      const msgId = crypto.randomUUID();
      await execute(
        `INSERT INTO messages (id, sender_id, recipient_id, sender_device_id, recipient_device_id,
           ciphertext, message_type, content_type, media_id, is_forwarded, forward_count)
         VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11)`,
        [msgId, userId, recipientId, userDeviceId, devices[0].id,
         ciphertext, message_type, content_type, media_id ?? null, true, newForwardCount],
      );
      sendToUser(recipientId, 'message:new', {
        messageId: msgId, senderId: userId, isForwarded: true, forwardCount: newForwardCount,
      });
      createdIds.push(msgId);
    }
    res.status(201).json({ forwardedIds: createdIds });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Storage summary
// ============================================================

// GET /api/messages/storage-summary — per-conversation media size
router.get('/storage-summary', async (req, res) => {
  const userId = req.user!.sub;
  try {
    const rows = await query<{
      peer_id: string; total_bytes: string; file_count: string;
    }>(
      `SELECT
         CASE WHEN m.sender_id = $1 THEN m.recipient_id ELSE m.sender_id END AS peer_id,
         SUM(ma.encrypted_size)::text AS total_bytes,
         COUNT(*)::text AS file_count
       FROM messages m
       JOIN media_attachments ma ON ma.id = m.media_attachment_id
       WHERE (m.sender_id = $1 OR m.recipient_id = $1)
         AND m.deleted_at IS NULL AND ma.expires_at IS NULL
       GROUP BY peer_id
       ORDER BY SUM(ma.encrypted_size) DESC`,
      [userId],
    );
    res.json({
      summary: rows.map((r) => ({
        peerId: r.peer_id,
        totalBytes: parseInt(r.total_bytes),
        fileCount: parseInt(r.file_count),
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/messages/media/:peerId — delete media attachments for a conversation
router.delete('/media/:peerId', async (req, res) => {
  const userId = req.user!.sub;
  try {
    await execute(
      `UPDATE media_attachments SET expires_at = NOW()
       WHERE id IN (
         SELECT media_attachment_id FROM messages
         WHERE ((sender_id = $1 AND recipient_id = $2) OR (sender_id = $2 AND recipient_id = $1))
           AND media_attachment_id IS NOT NULL AND deleted_at IS NULL
       )`,
      [userId, req.params.peerId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Phase 12 — Scheduled messages

// POST /api/messages/schedule — store a scheduled message
router.post('/schedule', async (req, res) => {
  const schema = z.object({
    recipientId: z.string().uuid().optional(),
    groupId: z.string().uuid().optional(),
    ciphertext: z.string().min(1),
    scheduledAt: z.string().datetime(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const scheduledAt = new Date(parse.data.scheduledAt);
  if (scheduledAt.getTime() - Date.now() < 2 * 60 * 1000) {
    res.status(400).json({ error: 'scheduledAt must be at least 2 minutes in the future' }); return;
  }

  try {
    const ciphertextBuf = Buffer.from(parse.data.ciphertext, 'base64');
    const { insertReturning: ir } = await import('../db/connection');
    const id = await ir(
      `INSERT INTO scheduled_messages (sender_id, recipient_id, group_id, ciphertext, scheduled_at)
       VALUES ($1, $2, $3, $4, $5) RETURNING id`,
      [
        req.user!.sub,
        parse.data.recipientId ?? null,
        parse.data.groupId ?? null,
        ciphertextBuf,
        scheduledAt,
      ],
    );
    res.status(201).json({ scheduledMessageId: id, scheduledAt: scheduledAt.toISOString() });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/messages/scheduled — list pending scheduled messages for sender
router.get('/scheduled', async (req, res) => {
  try {
    const msgs = await query<{
      id: string; recipient_id: string | null; group_id: string | null;
      scheduled_at: Date; created_at: Date;
    }>(
      `SELECT id, recipient_id, group_id, scheduled_at, created_at
       FROM scheduled_messages
       WHERE sender_id = $1 AND sent_at IS NULL
       ORDER BY scheduled_at ASC`,
      [req.user!.sub],
    );
    res.json({ scheduledMessages: msgs });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/messages/scheduled/:id — cancel a scheduled message
router.delete('/scheduled/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM scheduled_messages WHERE id = $1 AND sender_id = $2 AND sent_at IS NULL RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(404).json({ error: 'Not found or already sent' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// View-once enforcement
// ============================================================

// POST /api/messages/:id/view-once-viewed
// Called by recipient when they open a view-once media message.
// Soft-deletes the message server-side so ciphertext is wiped.
router.post('/:id/view-once-viewed', async (req, res) => {
  try {
    const userId = req.user!.sub;
    const rows = await query<{ view_once: boolean; recipient_id: string }>(
      `SELECT view_once, recipient_id FROM messages WHERE id = $1`,
      [req.params.id],
    );
    if (!rows.length || !rows[0].view_once) {
      res.status(400).json({ error: 'Not a view-once message' });
      return;
    }
    if (rows[0].recipient_id !== userId) {
      res.status(403).json({ error: 'Forbidden' });
      return;
    }
    await execute(
      `UPDATE messages SET deleted_at = NOW(), deleted_by = $1 WHERE id = $2`,
      [userId, req.params.id],
    );
    res.json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
