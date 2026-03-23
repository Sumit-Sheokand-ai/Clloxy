import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';

const router = Router();
router.use(authenticate);

// GET /api/status-audience — get the user's custom status audience list
router.get('/', async (req, res) => {
  try {
    const rows = await query<{ contact_id: string; display_name: string; avatar_url: string | null }>(
      `SELECT spcl.contact_id, u.display_name, u.avatar_url
       FROM status_privacy_custom_list spcl
       JOIN users u ON u.id = spcl.contact_id
       WHERE spcl.user_id = $1
       ORDER BY u.display_name ASC`,
      [req.user!.sub],
    );
    res.json({ contacts: rows.map((r) => ({ contactId: r.contact_id, displayName: r.display_name, avatarUrl: r.avatar_url })) });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/status-audience — replace the entire custom audience list
router.put('/', async (req, res) => {
  const schema = z.object({
    contactIds: z.array(z.string().uuid()).max(500),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const userId = req.user!.sub;
  try {
    // Delete existing, then bulk-insert new list
    await execute(`DELETE FROM status_privacy_custom_list WHERE user_id = $1`, [userId]);
    if (parse.data.contactIds.length > 0) {
      const rows = parse.data.contactIds.map((cid) => `('${userId}', '${cid}')`).join(', ');
      await execute(
        `INSERT INTO status_privacy_custom_list (user_id, contact_id) VALUES ${rows} ON CONFLICT DO NOTHING`,
        [],
      );
    }
    // Also set the user's statusVisibility to CUSTOM
    await execute(
      `UPDATE users SET status_visibility = 'CUSTOM' WHERE id = $1`,
      [userId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/status-audience/:contactId — add a single contact to custom list
router.post('/:contactId', async (req, res) => {
  const contactId = req.params.contactId;
  if (!/^[0-9a-f-]{36}$/.test(contactId)) { res.status(400).json({ error: 'Invalid contactId' }); return; }

  try {
    await execute(
      `INSERT INTO status_privacy_custom_list (user_id, contact_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.user!.sub, contactId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/status-audience/:contactId — remove a single contact from custom list
router.delete('/:contactId', async (req, res) => {
  try {
    await execute(
      `DELETE FROM status_privacy_custom_list WHERE user_id = $1 AND contact_id = $2`,
      [req.user!.sub, req.params.contactId],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
