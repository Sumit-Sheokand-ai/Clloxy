import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning, transaction } from '../db/connection';
import { sendToUser, userSockets } from '../websocket/server';
import { pushService } from '../services/push.service';
import crypto from 'crypto';

const router = Router();
router.use(authenticate);

// GET /api/broadcast — list owned broadcast lists
router.get('/', async (req, res) => {
  try {
    const lists = await query<{ id: string; name: string; created_at: Date; recipient_count: number }>(
      `SELECT bl.id, bl.name, bl.created_at,
              (SELECT COUNT(*) FROM broadcast_recipients WHERE broadcast_id = bl.id)::int AS recipient_count
       FROM broadcast_lists bl WHERE bl.owner_id = $1 ORDER BY bl.created_at DESC`,
      [req.user!.sub],
    );
    res.json({ lists });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/broadcast — create a broadcast list
router.post('/', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100),
    recipientIds: z.array(z.string().uuid()).min(1).max(256),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const broadcastId = crypto.randomUUID();
    await transaction(async (client) => {
      await client.query(
        `INSERT INTO broadcast_lists (id, owner_id, name) VALUES ($1, $2, $3)`,
        [broadcastId, req.user!.sub, parse.data.name],
      );
      for (const rid of parse.data.recipientIds) {
        await client.query(
          `INSERT INTO broadcast_recipients (broadcast_id, recipient_id) VALUES ($1, $2)`,
          [broadcastId, rid],
        );
      }
    });
    res.status(201).json({ broadcastId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/broadcast/:id/send — fan out message to all recipients as 1:1 messages
router.post('/:id/send', async (req, res) => {
  const schema = z.object({
    ciphertexts: z.array(z.object({
      recipientId: z.string().uuid(),
      recipientDeviceId: z.string().uuid(),
      ciphertext: z.string(),
      messageType: z.enum(['WHISPER', 'PREKEY']),
    })).min(1),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  // Verify ownership
  const list = await query<{ id: string }>(
    `SELECT id FROM broadcast_lists WHERE id = $1 AND owner_id = $2`,
    [req.params.id, req.user!.sub],
  );
  if (!list.length) { res.status(404).json({ error: 'Broadcast list not found' }); return; }

  try {
    const sentIds: string[] = [];
    const now = new Date();
    for (const c of parse.data.ciphertexts) {
      const msgId = await insertReturning(
        `INSERT INTO messages (sender_id, recipient_id, sender_device_id, recipient_device_id,
           ciphertext, message_type, server_timestamp)
         VALUES ($1, $2, $3, $4, $5, $6, $7) RETURNING id`,
        [
          req.user!.sub, c.recipientId, req.user!.deviceId, c.recipientDeviceId,
          Buffer.from(c.ciphertext, 'base64'), c.messageType, now,
        ],
      );
      sentIds.push(msgId as string);

      if (userSockets.has(c.recipientId)) {
        sendToUser(c.recipientId, 'message:deliver', {
          messageId: msgId,
          senderId: req.user!.sub,
          ciphertext: c.ciphertext,
          messageType: c.messageType,
          serverTimestamp: now,
          isBroadcast: true,
        });
      } else {
        await pushService.sendNewMessagePush(c.recipientId);
      }
    }
    res.json({ sent: sentIds.length, messageIds: sentIds });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/broadcast/:id — delete broadcast list
router.delete('/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM broadcast_lists WHERE id = $1 AND owner_id = $2 RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
