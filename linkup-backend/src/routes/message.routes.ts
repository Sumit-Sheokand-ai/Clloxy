import { Router } from 'express';
import { z } from 'zod';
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

export default router;
