import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { query } from '../db/connection';

const router = Router();

/**
 * POST /api/ws/ticket
 * Issues a one-time 30-second WebSocket auth ticket.
 * Client passes the returned UUID as the Sec-WebSocket-Protocol header
 * when opening the WS connection (avoids JWT in URL / access logs).
 */
router.post('/ticket', authenticate, async (req, res) => {
  try {
    const rows = await query<{ id: string }>(
      `INSERT INTO ws_tickets (user_id, device_id) VALUES ($1, $2) RETURNING id`,
      [req.user!.sub, req.user!.deviceId],
    );
    res.json({ ticket: rows[0].id });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
