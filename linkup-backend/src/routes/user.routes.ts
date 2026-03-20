import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, transaction } from '../db/connection';
import { getRedis } from '../config/redis';
import { tokenRevocationService } from '../services/token-revocation.service';

const router = Router();

// --- Profile ---

router.get('/me', authenticate, async (req, res) => {
  try {
    const rows = await query<{ display_name: string; avatar_url: string | null; phone: string }>(
      `SELECT display_name, avatar_url, phone FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'User not found' }); return; }
    const row = rows[0];
    res.json({ displayName: row.display_name, avatarUrl: row.avatar_url ?? null, phone: row.phone });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.put('/me', authenticate, async (req, res) => {
  const parse = z.object({
    displayName: z.string().min(1).max(50).optional(),
    avatarUrl: z.string().max(512).optional(),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const { displayName, avatarUrl } = parse.data;
  if (!displayName && !avatarUrl) { res.status(400).json({ error: 'Nothing to update' }); return; }

  try {
    if (displayName && avatarUrl) {
      await execute(
        `UPDATE users SET display_name = $1, avatar_url = $2 WHERE id = $3`,
        [displayName, avatarUrl, req.user!.sub],
      );
    } else if (displayName) {
      await execute(
        `UPDATE users SET display_name = $1 WHERE id = $2`,
        [displayName, req.user!.sub],
      );
    } else {
      await execute(
        `UPDATE users SET avatar_url = $1 WHERE id = $2`,
        [avatarUrl, req.user!.sub],
      );
    }
    res.status(200).json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Account Deletion ---

router.delete('/me', authenticate, async (req, res) => {
  const userId = req.user!.sub;
  try {
    await transaction(async (client) => {
      await client.query(
        `UPDATE users SET deletion_requested_at = NOW() WHERE id = $1`,
        [userId],
      );
      await client.query(
        `UPDATE refresh_tokens SET revoked_at = NOW() WHERE user_id = $1 AND revoked_at IS NULL`,
        [userId],
      );
      await client.query(
        `DELETE FROM devices WHERE user_id = $1`,
        [userId],
      );
      await client.query(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1
         WHERE sender_id = $1 AND deleted_at IS NULL`,
        [userId],
      );
    });
    // Immediately revoke all live access tokens
    await tokenRevocationService.setRevokeAllBefore(userId, Date.now());
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Presence ---

router.get('/:id/presence', authenticate, async (req, res) => {
  const redis = getRedis();
  const targetId = req.params.id;
  try {
    const online = redis ? (await redis.exists(`presence:${targetId}`)) === 1 : false;
    if (online) {
      res.json({ userId: targetId, online: true, lastSeenAt: null });
      return;
    }
    const rows = await query<{ last_seen_at: Date | null }>(
      `SELECT last_seen_at FROM users WHERE id = $1`,
      [targetId],
    );
    res.json({ userId: targetId, online: false, lastSeenAt: rows[0]?.last_seen_at ?? null });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Blocking ---

// List blocked users
router.get('/blocks', authenticate, async (req, res) => {
  try {
    const blocks = await query<{ blocked_id: string }>(
      `SELECT blocked_id FROM user_blocks WHERE blocker_id = $1`,
      [req.user!.sub],
    );
    res.json({ blockedIds: blocks.map((b) => b.blocked_id) });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Block a user
router.post('/:id/block', authenticate, async (req, res) => {
  try {
    await execute(
      `INSERT INTO user_blocks (blocker_id, blocked_id) VALUES ($1, $2)
       ON CONFLICT (blocker_id, blocked_id) DO NOTHING`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Unblock a user
router.delete('/:id/block', authenticate, async (req, res) => {
  try {
    await execute(
      `DELETE FROM user_blocks WHERE blocker_id = $1 AND blocked_id = $2`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Contact Discovery (privacy-preserving — uses SHA-256 phone hashes) ---

router.post('/discover', authenticate, async (req, res) => {
  const parse = z.object({
    phoneHashes: z.array(z.string().length(64)).min(1).max(500),
  }).safeParse(req.body);

  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const matches = await query<{ phone_hash: string; id: string; display_name: string }>(
      `SELECT phone_hash, id, display_name
       FROM users
       WHERE phone_hash = ANY($1) AND deleted_at IS NULL AND phone_hash IS NOT NULL`,
      [parse.data.phoneHashes],
    );

    // Never return raw phone numbers
    res.json({
      matches: matches.map((m) => ({
        phoneHash: m.phone_hash,
        userId: m.id,
        displayName: m.display_name,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
