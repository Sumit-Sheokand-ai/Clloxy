import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning } from '../db/connection';

const router = Router();
router.use(authenticate);

// GET /api/quick-replies — list all quick replies for the user
router.get('/', async (req, res) => {
  try {
    const replies = await query<{ id: string; shortcut: string; message: string; created_at: Date }>(
      `SELECT id, shortcut, message, created_at FROM quick_replies WHERE user_id = $1 ORDER BY shortcut ASC`,
      [req.user!.sub],
    );
    res.json({ quickReplies: replies });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/quick-replies — create a quick reply
router.post('/', async (req, res) => {
  const schema = z.object({
    shortcut: z.string().min(1).max(25).regex(/^\/\S+/, 'Shortcut must start with /'),
    message: z.string().min(1).max(1000),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed', details: parse.error.flatten() }); return; }

  try {
    const id = await insertReturning(
      `INSERT INTO quick_replies (user_id, shortcut, message) VALUES ($1, $2, $3) RETURNING id`,
      [req.user!.sub, parse.data.shortcut, parse.data.message],
    );
    res.status(201).json({ id, shortcut: parse.data.shortcut });
  } catch (err: unknown) {
    const dbErr = err as { code?: string };
    if (dbErr.code === '23505') {
      res.status(409).json({ error: 'Shortcut already exists' }); return;
    }
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/quick-replies/:id — update a quick reply
router.put('/:id', async (req, res) => {
  const schema = z.object({
    shortcut: z.string().min(1).max(25).regex(/^\/\S+/).optional(),
    message: z.string().min(1).max(1000).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }
  if (!parse.data.shortcut && !parse.data.message) {
    res.status(400).json({ error: 'Nothing to update' }); return;
  }

  const sets: string[] = ['updated_at = NOW()'];
  const values: unknown[] = [req.user!.sub, req.params.id];
  let i = 3;
  if (parse.data.shortcut) { sets.push(`shortcut = $${i++}`); values.push(parse.data.shortcut); }
  if (parse.data.message)  { sets.push(`message = $${i++}`);  values.push(parse.data.message); }

  try {
    const result = await query<{ id: string }>(
      `UPDATE quick_replies SET ${sets.join(', ')} WHERE user_id = $1 AND id = $2 RETURNING id`,
      values,
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/quick-replies/:id — delete a quick reply
router.delete('/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM quick_replies WHERE id = $1 AND user_id = $2 RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
