import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning } from '../db/connection';
import crypto from 'crypto';

const router = Router();
router.use(authenticate);

// POST /api/communities — create community
router.post('/', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100),
    description: z.string().max(500).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const inviteToken = crypto.randomBytes(16).toString('hex');
    const communityId = await insertReturning(
      `INSERT INTO communities (name, description, created_by, invite_token) VALUES ($1, $2, $3, $4) RETURNING id`,
      [parse.data.name, parse.data.description ?? null, req.user!.sub, inviteToken],
    );
    await execute(
      `INSERT INTO community_members (community_id, user_id, role) VALUES ($1, $2, 'ADMIN')`,
      [communityId, req.user!.sub],
    );
    res.status(201).json({ communityId, inviteToken });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/communities — list user's communities
router.get('/', async (req, res) => {
  try {
    const communities = await query<{ id: string; name: string; description: string | null; avatar_url: string | null; role: string }>(
      `SELECT c.id, c.name, c.description, c.avatar_url, cm.role
       FROM communities c
       JOIN community_members cm ON cm.community_id = c.id AND cm.user_id = $1 AND cm.removed_at IS NULL
       ORDER BY c.name`,
      [req.user!.sub],
    );
    res.json({ communities });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/communities/:id — community info
router.get('/:id', async (req, res) => {
  try {
    const rows = await query<{ id: string; name: string; description: string | null; avatar_url: string | null; created_by: string; invite_token: string | null }>(
      `SELECT id, name, description, avatar_url, created_by, invite_token FROM communities WHERE id = $1`,
      [req.params.id],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found' }); return; }

    const members = await query<{ user_id: string; display_name: string; role: string }>(
      `SELECT cm.user_id, u.display_name, cm.role
       FROM community_members cm JOIN users u ON u.id = cm.user_id
       WHERE cm.community_id = $1 AND cm.removed_at IS NULL`,
      [req.params.id],
    );

    const groups = await query<{ group_id: string; name: string }>(
      `SELECT cg.group_id, g.name FROM community_groups cg JOIN groups_tbl g ON g.id = cg.group_id WHERE cg.community_id = $1`,
      [req.params.id],
    );

    const c = rows[0];
    const isAdmin = c.created_by === req.user!.sub;
    res.json({ ...c, inviteToken: isAdmin ? c.invite_token : undefined, members, groups });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/communities/:id/groups — admin adds a group
router.post('/:id/groups', async (req, res) => {
  const schema = z.object({ groupId: z.string().uuid() });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const adminCheck = await query<{ user_id: string }>(
      `SELECT user_id FROM community_members WHERE community_id = $1 AND user_id = $2 AND role = 'ADMIN' AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!adminCheck.length) { res.status(403).json({ error: 'Admin only' }); return; }

    await execute(
      `INSERT INTO community_groups (community_id, group_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.params.id, parse.data.groupId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/communities/join/:token — join via invite token
router.post('/join/:token', async (req, res) => {
  try {
    const rows = await query<{ id: string }>(
      `SELECT id FROM communities WHERE invite_token = $1`,
      [req.params.token],
    );
    if (!rows.length) { res.status(404).json({ error: 'Invalid invite token' }); return; }

    const communityId = rows[0].id;
    await execute(
      `INSERT INTO community_members (community_id, user_id) VALUES ($1, $2)
       ON CONFLICT (community_id, user_id) DO UPDATE SET removed_at = NULL`,
      [communityId, req.user!.sub],
    );
    res.json({ communityId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
