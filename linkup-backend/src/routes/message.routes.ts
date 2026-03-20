import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';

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
       WHERE recipient_id = $1 AND recipient_device_id = $2 AND delivered_at IS NULL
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
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Delete message after client has processed it
router.delete('/:id', async (req, res) => {
  try {
    await execute(
      `DELETE FROM messages WHERE id = $1 AND recipient_id = $2`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(204).send();
  }
});

export default router;
