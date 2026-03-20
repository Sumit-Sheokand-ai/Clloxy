import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';
import { z } from 'zod';

const router = Router();

router.get('/me', authenticate, async (req, res) => {
  try {
    const rows = await query<{ display_name: string; avatar_url: string | null; phone: string }>(
      `SELECT display_name, avatar_url, phone FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'User not found' }); return; }
    const row = rows[0];
    res.json({ displayName: row.display_name, avatarUrl: row.avatar_url ?? null, phone: row.phone });
  } catch (err) {
    console.error('GET /api/users/me error:', err);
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
  } catch (err) {
    console.error('PUT /api/users/me error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
