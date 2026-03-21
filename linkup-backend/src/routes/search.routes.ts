import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { query } from '../db/connection';

const router = Router();
router.use(authenticate);

// GET /api/search/contacts?q= — search user's contacts by display_name
router.get('/contacts', async (req, res) => {
  const q = (req.query.q as string | undefined)?.trim() ?? '';
  if (!q) { res.json({ results: [] }); return; }

  try {
    const results = await query<{ id: string; display_name: string; avatar_url: string | null; phone_number: string }>(
      `SELECT u.id, u.display_name, u.avatar_url, u.phone_number
       FROM contacts c
       JOIN users u ON u.id = c.contact_user_id
       WHERE c.owner_id = $1 AND u.display_name ILIKE $2
       ORDER BY u.display_name
       LIMIT 50`,
      [req.user!.sub, `%${q}%`],
    );
    res.json({ results });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/search/groups?q= — search user's groups by name
router.get('/groups', async (req, res) => {
  const q = (req.query.q as string | undefined)?.trim() ?? '';
  if (!q) { res.json({ results: [] }); return; }

  try {
    const results = await query<{ id: string; name: string; avatar_url: string | null; member_count: number }>(
      `SELECT g.id, g.name, g.avatar_url,
              (SELECT COUNT(*) FROM group_members gm WHERE gm.group_id = g.id AND gm.removed_at IS NULL)::int AS member_count
       FROM groups_tbl g
       JOIN group_members gm2 ON gm2.group_id = g.id AND gm2.user_id = $1 AND gm2.removed_at IS NULL
       WHERE g.name ILIKE $2
       ORDER BY g.name
       LIMIT 50`,
      [req.user!.sub, `%${q}%`],
    );
    res.json({ results });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/search/channels?q= — search public channels by name
router.get('/channels', async (req, res) => {
  const q = (req.query.q as string | undefined)?.trim() ?? '';
  if (!q) { res.json({ results: [] }); return; }

  try {
    const results = await query<{ id: string; name: string; description: string | null; avatar_url: string | null; follower_count: number }>(
      `SELECT c.id, c.name, c.description, c.avatar_url,
              (SELECT COUNT(*) FROM channel_followers cf WHERE cf.channel_id = c.id)::int AS follower_count
       FROM channels c
       WHERE c.name ILIKE $1
       ORDER BY follower_count DESC, c.name
       LIMIT 50`,
      [`%${q}%`],
    );
    res.json({ results });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
