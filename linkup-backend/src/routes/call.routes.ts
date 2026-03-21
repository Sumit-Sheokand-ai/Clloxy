import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, insertReturning } from '../db/connection';
import crypto from 'crypto';
import { generateLiveKitToken } from '../services/livekit.service';

const router = Router();
router.use(authenticate);

// GET /api/calls/history — paginated call history
router.get('/history', async (req, res) => {
  const parse = z.object({
    before: z.string().datetime().optional(),
    limit: z.coerce.number().min(1).max(100).default(50),
  }).safeParse(req.query);

  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }
  const { before, limit } = parse.data;
  const userId = req.user!.sub;

  try {
    const calls = await query<{
      id: string; initiator_id: string; recipient_id: string;
      call_type: string; started_at: Date; answered_at: Date | null;
      ended_at: Date | null; duration_seconds: number | null; end_reason: string | null;
      peer_display_name: string; peer_avatar_url: string | null;
    }>(
      `SELECT cl.id, cl.initiator_id, cl.recipient_id, cl.call_type,
              cl.started_at, cl.answered_at, cl.ended_at, cl.duration_seconds, cl.end_reason,
              u.display_name AS peer_display_name, u.avatar_url AS peer_avatar_url
       FROM call_logs cl
       JOIN users u ON u.id = CASE WHEN cl.initiator_id = $1 THEN cl.recipient_id ELSE cl.initiator_id END
       WHERE (cl.initiator_id = $1 OR cl.recipient_id = $1)
         ${before ? 'AND cl.started_at < $3' : ''}
       ORDER BY cl.started_at DESC
       LIMIT $2`,
      before ? [userId, limit, before] : [userId, limit],
    );

    res.json({
      calls: calls.map((c) => ({
        id: c.id,
        isIncoming: c.recipient_id === userId,
        isVideo: c.call_type === 'video',
        isMissed: !c.answered_at && c.end_reason !== 'cancelled',
        peerId: c.initiator_id === userId ? c.recipient_id : c.initiator_id,
        peerName: c.peer_display_name,
        peerAvatarUrl: c.peer_avatar_url,
        startedAt: c.started_at,
        durationSeconds: c.duration_seconds,
        endReason: c.end_reason,
      })),
      nextCursor: calls.length === limit ? calls[calls.length - 1]!.started_at.toISOString() : null,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/calls/:callId/livekit-token — returns LiveKit room token for the caller/answerer
router.post('/:callId/livekit-token', async (req, res) => {
  const { callId } = req.params;
  const userId = req.user!.sub;

  if (!callId || !/^[a-zA-Z0-9_-]+$/.test(callId)) {
    res.status(400).json({ error: 'Invalid callId' });
    return;
  }

  try {
    const roomName = `call-${callId}`;
    const token = generateLiveKitToken(userId, roomName);
    const livekitUrl = process.env.LIVEKIT_URL ?? '';

    res.json({ token, roomName, livekitUrl });
  } catch (err) {
    console.error('LiveKit token error:', err);
    res.status(500).json({ error: 'Failed to generate call token' });
  }
});

// POST /api/calls — log a call (called by WebSocket handler on call:end)
router.post('/', async (req, res) => {
  const schema = z.object({
    recipientId: z.string().uuid(),
    callType: z.enum(['audio', 'video']),
    startedAt: z.string().datetime(),
    answeredAt: z.string().datetime().optional(),
    endedAt: z.string().datetime().optional(),
    durationSeconds: z.number().int().min(0).optional(),
    endReason: z.enum(['completed', 'missed', 'declined', 'cancelled', 'failed']).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const id = await insertReturning(
      `INSERT INTO call_logs (id, initiator_id, recipient_id, call_type,
         started_at, answered_at, ended_at, duration_seconds, end_reason)
       VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9) RETURNING id`,
      [
        crypto.randomUUID(),
        req.user!.sub,
        parse.data.recipientId,
        parse.data.callType,
        parse.data.startedAt,
        parse.data.answeredAt ?? null,
        parse.data.endedAt ?? null,
        parse.data.durationSeconds ?? null,
        parse.data.endReason ?? null,
      ],
    );
    res.status(201).json({ callId: id });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
