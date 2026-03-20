import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, transaction } from '../db/connection';
import crypto from 'crypto';

const router = Router();

router.use(authenticate);

// Create group
router.post('/', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100),
    memberUserIds: z.array(z.string().uuid()).min(1).max(256),
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    const groupId = crypto.randomUUID();

    await transaction(async (client) => {
      await client.query(
        `INSERT INTO groups_tbl (id, name, created_by) VALUES ($1, $2, $3)`,
        [groupId, parse.data.name, req.user!.sub],
      );

      await client.query(
        `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'ADMIN')`,
        [groupId, req.user!.sub],
      );

      const otherMembers = parse.data.memberUserIds.filter((id) => id !== req.user!.sub);
      for (const userId of otherMembers) {
        await client.query(
          `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER')`,
          [groupId, userId],
        );
      }
    });

    res.status(201).json({ groupId });
  } catch (err) {
    console.error('Create group error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Add member
router.post('/:id/members', async (req, res) => {
  const schema = z.object({ userId: z.string().uuid() });
  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    await execute(
      `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER')`,
      [req.params.id, parse.data.userId],
    );
    res.status(201).json({ message: 'Member added. Clients must re-distribute sender keys.' });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Remove member
router.delete('/:id/members/:userId', async (req, res) => {
  try {
    await execute(
      `UPDATE group_members SET removed_at = NOW() WHERE group_id = $1 AND user_id = $2`,
      [req.params.id, req.params.userId],
    );

    await execute(
      `DELETE FROM sender_keys WHERE group_id = $1`,
      [req.params.id],
    );

    res.status(200).json({
      message: 'Member removed. All clients must rotate and re-distribute sender keys.',
    });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Upload sender key distribution for a group
router.post('/:id/sender-key', async (req, res) => {
  const schema = z.object({
    distributionId: z.string().uuid(),
    distributionMessage: z.string().min(1), // base64
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    const distMsgBuf = Buffer.from(parse.data.distributionMessage, 'base64');

    await execute(
      `INSERT INTO sender_keys (group_id, device_id, distribution_id, distribution_message)
       VALUES ($1, $2, $3, $4)
       ON CONFLICT (group_id, device_id) DO UPDATE
         SET distribution_id      = EXCLUDED.distribution_id,
             distribution_message = EXCLUDED.distribution_message`,
      [req.params.id, req.user!.deviceId, parse.data.distributionId, distMsgBuf],
    );

    res.status(204).send();
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get sender keys for a group
router.get('/:id/sender-keys', async (req, res) => {
  try {
    const keys = await query<{
      device_id: string;
      distribution_id: string;
      distribution_message: Buffer;
    }>(
      `SELECT device_id, distribution_id, distribution_message FROM sender_keys WHERE group_id = $1`,
      [req.params.id],
    );

    res.json({
      distributions: keys.map((k) => ({
        deviceId: k.device_id,
        distributionId: k.distribution_id,
        distributionMessage: k.distribution_message.toString('base64'),
      })),
    });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
