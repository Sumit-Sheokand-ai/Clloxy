import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';

const router = Router();
router.use(authenticate);

const scheduleSchema = z.object({
  from: z.string().regex(/^\d{2}:\d{2}$/),
  to:   z.string().regex(/^\d{2}:\d{2}$/),
  days: z.array(z.number().int().min(0).max(6)),
}).nullable().optional();

// GET /api/away-message — get current away message settings
router.get('/', async (req, res) => {
  try {
    const rows = await query<{
      id: string; is_enabled: boolean; message: string; schedule: unknown; audience: string;
    }>(
      `SELECT id, is_enabled, message, schedule, audience FROM away_messages WHERE user_id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) {
      res.json({ isEnabled: false, message: '', schedule: null, audience: 'ALL' });
      return;
    }
    const r = rows[0];
    res.json({ id: r.id, isEnabled: r.is_enabled, message: r.message, schedule: r.schedule, audience: r.audience });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/away-message — create or update away message settings
router.put('/', async (req, res) => {
  const schema = z.object({
    isEnabled: z.boolean().optional(),
    message:   z.string().min(1).max(1000).optional(),
    schedule:  scheduleSchema,
    audience:  z.enum(['ALL', 'CONTACTS', 'NON_CONTACTS']).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed', details: parse.error.flatten() }); return; }

  const { isEnabled, message, schedule, audience } = parse.data;

  try {
    await execute(
      `INSERT INTO away_messages (user_id, is_enabled, message, schedule, audience)
       VALUES ($1, $2, $3, $4, $5)
       ON CONFLICT (user_id) DO UPDATE SET
         is_enabled = COALESCE($2, away_messages.is_enabled),
         message    = COALESCE($3, away_messages.message),
         schedule   = COALESCE($4::jsonb, away_messages.schedule),
         audience   = COALESCE($5, away_messages.audience),
         updated_at = NOW()`,
      [
        req.user!.sub,
        isEnabled ?? false,
        message ?? '',
        schedule !== undefined ? JSON.stringify(schedule) : null,
        audience ?? 'ALL',
      ],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
