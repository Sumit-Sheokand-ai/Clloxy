import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning } from '../db/connection';
import { fanOutChannelPost } from '../websocket/handlers/channel.handler';
import crypto from 'crypto';

const router = Router();
router.use(authenticate);

// POST /api/channels — create a channel
router.post('/', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100),
    description: z.string().max(500).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const inviteToken = crypto.randomBytes(16).toString('hex');
    const channelId = await insertReturning(
      `INSERT INTO channels (name, description, owner_id, invite_token) VALUES ($1, $2, $3, $4) RETURNING id`,
      [parse.data.name, parse.data.description ?? null, req.user!.sub, inviteToken],
    );
    // Auto-follow own channel
    await execute(
      `INSERT INTO channel_followers (channel_id, user_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [channelId, req.user!.sub],
    );
    res.status(201).json({ channelId, inviteToken });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/channels — list channels (following + discover)
router.get('/', async (req, res) => {
  const type = req.query.type as string | undefined; // 'following' | 'discover'
  try {
    if (type === 'following') {
      const channels = await query<{ id: string; name: string; description: string | null; avatar_url: string | null }>(
        `SELECT c.id, c.name, c.description, c.avatar_url
         FROM channels c
         JOIN channel_followers cf ON cf.channel_id = c.id AND cf.user_id = $1
         ORDER BY c.name`,
        [req.user!.sub],
      );
      res.json({ channels });
    } else {
      // Discover: all channels, mark followed
      const channels = await query<{
        id: string; name: string; description: string | null; avatar_url: string | null;
        follower_count: number; is_following: boolean;
      }>(
        `SELECT c.id, c.name, c.description, c.avatar_url,
                (SELECT COUNT(*) FROM channel_followers cf2 WHERE cf2.channel_id = c.id)::int AS follower_count,
                EXISTS(SELECT 1 FROM channel_followers cf3 WHERE cf3.channel_id = c.id AND cf3.user_id = $1) AS is_following
         FROM channels c
         ORDER BY follower_count DESC, c.name
         LIMIT 100`,
        [req.user!.sub],
      );
      res.json({ channels });
    }
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/channels/:id — channel info
router.get('/:id', async (req, res) => {
  try {
    const rows = await query<{
      id: string; name: string; description: string | null; avatar_url: string | null;
      owner_id: string; invite_token: string | null;
    }>(
      `SELECT id, name, description, avatar_url, owner_id, invite_token FROM channels WHERE id = $1`,
      [req.params.id],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found' }); return; }
    const ch = rows[0];
    const isOwner = ch.owner_id === req.user!.sub;
    res.json({ ...ch, inviteToken: isOwner ? ch.invite_token : undefined });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/channels/:id — owner only
router.delete('/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM channels WHERE id = $1 AND owner_id = $2 RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(403).json({ error: 'Forbidden or not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/channels/:id/follow
router.post('/:id/follow', async (req, res) => {
  try {
    await execute(
      `INSERT INTO channel_followers (channel_id, user_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/channels/:id/follow
router.delete('/:id/follow', async (req, res) => {
  try {
    await execute(
      `DELETE FROM channel_followers WHERE channel_id = $1 AND user_id = $2`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/channels/:id/posts — owner only; fan-out to followers
router.post('/:id/posts', async (req, res) => {
  const schema = z.object({
    ciphertext: z.string().min(1),
    contentType: z.string().default('text'),
    mediaId: z.string().uuid().optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const ownerCheck = await query<{ owner_id: string }>(
      `SELECT owner_id FROM channels WHERE id = $1`,
      [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].owner_id !== req.user!.sub) {
      res.status(403).json({ error: 'Only channel owner can post' }); return;
    }

    const ciphertextBuf = Buffer.from(parse.data.ciphertext, 'base64');
    const postId = await insertReturning(
      `INSERT INTO channel_posts (channel_id, sender_id, ciphertext, content_type, media_id)
       VALUES ($1, $2, $3, $4, $5) RETURNING id`,
      [req.params.id, req.user!.sub, ciphertextBuf, parse.data.contentType, parse.data.mediaId ?? null],
    );

    // WS fan-out to online followers
    await fanOutChannelPost(req.params.id, postId, parse.data.ciphertext, req.user!.sub);

    res.status(201).json({ postId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/channels/:id/posts — followers/owner only, paginated
router.get('/:id/posts', async (req, res) => {
  const before = req.query.before as string | undefined;
  const limit = Math.min(parseInt(req.query.limit as string ?? '50', 10), 100);

  try {
    const accessCheck = await query<{ user_id: string }>(
      `SELECT user_id FROM channel_followers WHERE channel_id = $1 AND user_id = $2
       UNION SELECT owner_id AS user_id FROM channels WHERE id = $1 AND owner_id = $2`,
      [req.params.id, req.user!.sub],
    );
    if (!accessCheck.length) { res.status(403).json({ error: 'Not a follower' }); return; }

    const posts = await query<{ id: string; ciphertext: Buffer; content_type: string; server_timestamp: Date; media_id: string | null }>(
      `SELECT id, ciphertext, content_type, server_timestamp, media_id
       FROM channel_posts
       WHERE channel_id = $1 AND deleted_at IS NULL
         ${before ? `AND server_timestamp < $3` : ''}
       ORDER BY server_timestamp DESC
       LIMIT $2`,
      before ? [req.params.id, limit, new Date(before)] : [req.params.id, limit],
    );

    res.json({
      posts: posts.map((p) => ({ ...p, ciphertext: p.ciphertext.toString('base64') })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/channels/:id/posts/:postId/react
router.post('/:id/posts/:postId/react', async (req, res) => {
  const schema = z.object({ emoji: z.string().max(10) });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `INSERT INTO channel_post_reactions (post_id, user_id, emoji)
       VALUES ($1, $2, $3)
       ON CONFLICT (post_id, user_id) DO UPDATE SET emoji = EXCLUDED.emoji`,
      [req.params.postId, req.user!.sub, parse.data.emoji],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/channels/:id/posts/:postId/react
router.delete('/:id/posts/:postId/react', async (req, res) => {
  try {
    await execute(
      `DELETE FROM channel_post_reactions WHERE post_id = $1 AND user_id = $2`,
      [req.params.postId, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Pin channel post (owner only — one pinned post at a time)
// ============================================================

router.post('/:id/posts/:postId/pin', async (req, res) => {
  try {
    const ownerCheck = await query<{ owner_id: string }>(
      `SELECT owner_id FROM channels WHERE id = $1`, [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].owner_id !== req.user!.sub) {
      res.status(403).json({ error: 'Only channel owner can pin posts' }); return;
    }
    // Unpin any existing pinned post first
    await execute(`UPDATE channel_posts SET is_pinned = FALSE WHERE channel_id = $1`, [req.params.id]);
    // Pin the new post
    await execute(
      `UPDATE channel_posts SET is_pinned = TRUE WHERE id = $1 AND channel_id = $2`,
      [req.params.postId, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/channels/:id/posts/:postId/pin — unpin
router.delete('/:id/posts/:postId/pin', async (req, res) => {
  try {
    const ownerCheck = await query<{ owner_id: string }>(
      `SELECT owner_id FROM channels WHERE id = $1`, [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].owner_id !== req.user!.sub) {
      res.status(403).json({ error: 'Only channel owner can unpin' }); return;
    }
    await execute(
      `UPDATE channel_posts SET is_pinned = FALSE WHERE id = $1 AND channel_id = $2`,
      [req.params.postId, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Star/unstar channel posts
// ============================================================

router.post('/:id/posts/:postId/star', async (req, res) => {
  try {
    await execute(
      `INSERT INTO starred_channel_posts (user_id, post_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.user!.sub, req.params.postId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.delete('/:id/posts/:postId/star', async (req, res) => {
  try {
    await execute(
      `DELETE FROM starred_channel_posts WHERE user_id = $1 AND post_id = $2`,
      [req.user!.sub, req.params.postId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/channels/:id/posts/starred — list starred posts in a channel
router.get('/:id/posts/starred', async (req, res) => {
  try {
    const posts = await query<{ id: string; ciphertext: Buffer; content_type: string; server_timestamp: Date; starred_at: Date }>(
      `SELECT cp.id, cp.ciphertext, cp.content_type, cp.server_timestamp, scp.starred_at
       FROM starred_channel_posts scp
       JOIN channel_posts cp ON cp.id = scp.post_id
       WHERE scp.user_id = $1 AND cp.channel_id = $2 AND cp.deleted_at IS NULL
       ORDER BY scp.starred_at DESC`,
      [req.user!.sub, req.params.id],
    );
    res.json({ posts: posts.map((p) => ({ ...p, ciphertext: p.ciphertext.toString('base64') })) });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Report a channel
// ============================================================

router.post('/:id/report', async (req, res) => {
  const parse = z.object({ reason: z.string().min(1).max(500) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `INSERT INTO channel_reports (channel_id, reporter_id, reason) VALUES ($1, $2, $3)`,
      [req.params.id, req.user!.sub, parse.data.reason],
    );
    res.status(201).json({ status: 'Report submitted. We will review it.' });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Update channel settings (owner only) — retention, description, etc.
// ============================================================

router.put('/:id', async (req, res) => {
  const schema = z.object({
    name:          z.string().min(1).max(100).optional(),
    description:   z.string().max(500).optional(),
    avatarUrl:     z.string().url().optional(),
    retentionDays: z.number().int().min(0).max(365).optional(), // 0 = forever
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const ownerCheck = await query<{ owner_id: string }>(
      `SELECT owner_id FROM channels WHERE id = $1`, [req.params.id],
    );
    if (!ownerCheck.length || ownerCheck[0].owner_id !== req.user!.sub) {
      res.status(403).json({ error: 'Owner only' }); return;
    }

    const sets: string[] = ['updated_at = NOW()'];
    const vals: unknown[] = [req.params.id];
    let i = 2;
    if (parse.data.name !== undefined)          { sets.push(`name = $${i++}`);           vals.push(parse.data.name); }
    if (parse.data.description !== undefined)   { sets.push(`description = $${i++}`);    vals.push(parse.data.description); }
    if (parse.data.avatarUrl !== undefined)     { sets.push(`avatar_url = $${i++}`);     vals.push(parse.data.avatarUrl); }
    if (parse.data.retentionDays !== undefined) { sets.push(`retention_days = $${i++}`); vals.push(parse.data.retentionDays); }
    if (sets.length === 1) { res.status(400).json({ error: 'Nothing to update' }); return; }

    await execute(`UPDATE channels SET ${sets.join(', ')} WHERE id = $1`, vals);
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
