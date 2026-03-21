import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning } from '../db/connection';
import crypto from 'crypto';

const router = Router();
router.use(authenticate);

// POST /api/status — create a new status
router.post('/', async (req, res) => {
  const schema = z.object({
    mediaUrl: z.string().url().optional(),
    mediaId: z.string().uuid().optional(),
    caption: z.string().max(700).optional(),
    contentType: z.enum(['image', 'video', 'text', 'voice']).default('image'),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const id = await insertReturning(
      `INSERT INTO user_status (id, user_id, media_url, media_id, caption, content_type)
       VALUES ($1, $2, $3, $4, $5, $6) RETURNING id`,
      [
        crypto.randomUUID(),
        req.user!.sub,
        parse.data.mediaUrl ?? null,
        parse.data.mediaId ?? null,
        parse.data.caption ?? null,
        parse.data.contentType,
      ],
    );
    res.status(201).json({ statusId: id });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/status/feed — get statuses from contacts (not expired), with privacy filter
router.get('/feed', async (req, res) => {
  try {
    // Fetch statuses, respecting status_visibility of each poster
    const statuses = await query<{
      id: string; user_id: string; display_name: string; avatar_url: string | null;
      media_url: string | null; caption: string | null; content_type: string;
      created_at: Date; expires_at: Date; view_count: number; viewed_by_me: boolean;
    }>(
      `SELECT us.id, us.user_id, u.display_name, u.avatar_url,
              us.media_url, us.caption, us.content_type, us.created_at, us.expires_at,
              (SELECT COUNT(*) FROM status_views sv WHERE sv.status_id = us.id)::int AS view_count,
              EXISTS(SELECT 1 FROM status_views sv WHERE sv.status_id = us.id AND sv.viewer_id = $1) AS viewed_by_me
       FROM user_status us
       JOIN users u ON u.id = us.user_id
       WHERE us.expires_at > NOW()
         AND (
           -- Own statuses always visible
           us.user_id = $1
           OR (
             -- Contact's status: check their visibility setting
             EXISTS (SELECT 1 FROM contacts c WHERE c.owner_id = $1 AND c.contact_user_id = us.user_id)
             AND COALESCE(u.status_visibility, 'CONTACTS') != 'NOBODY'
           )
         )
       ORDER BY us.user_id, us.created_at ASC`,
      [req.user!.sub],
    );
    res.json({ statuses });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/status/:id — get a single status by ID
router.get('/:id', async (req, res) => {
  try {
    const rows = await query<{
      id: string; user_id: string; display_name: string; avatar_url: string | null;
      media_url: string | null; caption: string | null; content_type: string;
      created_at: Date; expires_at: Date;
    }>(
      `SELECT us.id, us.user_id, u.display_name, u.avatar_url,
              us.media_url, us.caption, us.content_type, us.created_at, us.expires_at
       FROM user_status us
       JOIN users u ON u.id = us.user_id
       WHERE us.id = $1 AND us.expires_at > NOW()`,
      [req.params.id],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found or expired' }); return; }
    const s = rows[0];
    res.json({
      id: s.id,
      userId: s.user_id,
      displayName: s.display_name,
      avatarUrl: s.avatar_url,
      mediaUrl: s.media_url,
      caption: s.caption,
      contentType: s.content_type,
      createdAt: s.created_at,
      expiresAt: s.expires_at,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/status/:id/views — get viewers for own status
router.get('/:id/views', async (req, res) => {
  try {
    const ownerCheck = await query<{ user_id: string }>(
      `SELECT user_id FROM user_status WHERE id = $1`, [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].user_id !== req.user!.sub) {
      res.status(403).json({ error: 'Not your status' }); return;
    }
    const views = await query<{ viewer_id: string; display_name: string; viewed_at: Date }>(
      `SELECT sv.viewer_id, u.display_name, sv.viewed_at
       FROM status_views sv JOIN users u ON u.id = sv.viewer_id
       WHERE sv.status_id = $1 ORDER BY sv.viewed_at DESC`,
      [req.params.id],
    );
    res.json({ views });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/status/:id/view — mark a status as viewed
router.post('/:id/view', async (req, res) => {
  try {
    await execute(
      `INSERT INTO status_views (status_id, viewer_id) VALUES ($1, $2)
       ON CONFLICT DO NOTHING`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/status/:id/react — add/update reaction (WS also handles this)
router.post('/:id/react', async (req, res) => {
  const schema = z.object({ emoji: z.string().max(10) });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const ownerRows = await query<{ user_id: string }>(
      `SELECT user_id FROM user_status WHERE id = $1 AND expires_at > NOW()`,
      [req.params.id],
    );
    if (!ownerRows.length) { res.status(404).json({ error: 'Not found or expired' }); return; }

    await execute(
      `INSERT INTO status_reactions (status_id, reactor_id, emoji)
       VALUES ($1, $2, $3)
       ON CONFLICT (status_id, reactor_id) DO UPDATE SET emoji = EXCLUDED.emoji, reacted_at = NOW()`,
      [req.params.id, req.user!.sub, parse.data.emoji],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/status/:id/react — remove reaction
router.delete('/:id/react', async (req, res) => {
  try {
    await execute(
      `DELETE FROM status_reactions WHERE status_id = $1 AND reactor_id = $2`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/status/:id/reactions — list reactions (owner only)
router.get('/:id/reactions', async (req, res) => {
  try {
    const ownerCheck = await query<{ user_id: string }>(
      `SELECT user_id FROM user_status WHERE id = $1`,
      [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].user_id !== req.user!.sub) {
      res.status(403).json({ error: 'Not your status' }); return;
    }
    const reactions = await query<{ reactor_id: string; display_name: string; emoji: string; reacted_at: Date }>(
      `SELECT sr.reactor_id, u.display_name, sr.emoji, sr.reacted_at
       FROM status_reactions sr JOIN users u ON u.id = sr.reactor_id
       WHERE sr.status_id = $1 ORDER BY sr.reacted_at DESC`,
      [req.params.id],
    );
    res.json({ reactions });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/status/:id — delete own status
router.delete('/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM user_status WHERE id = $1 AND user_id = $2 RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
