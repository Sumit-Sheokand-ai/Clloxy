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

export default router;
