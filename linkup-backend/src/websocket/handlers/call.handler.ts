import { send, sendToUser, AuthenticatedWs } from '../server';
import { turnService } from '../../services/turn.service';
import { query, execute } from '../../db/connection';
import { logger } from '../../config/logger';
import crypto from 'crypto';

interface CallPayload {
  callId: string;
  recipientId?: string;
  offer?: unknown;
  answer?: unknown;
  candidate?: unknown;
  videoEnabled?: boolean;
  durationSeconds?: number;
  endReason?: string;
  startedAt?: string;
  answeredAt?: string;
}

export function registerCallHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  const p = payload as CallPayload;

  switch (type) {
    case 'call:initiate': {
      handleCallInitiate(ws, p).catch((err) => logger.error({ err }, 'call:initiate error'));
      break;
    }
    case 'call:answer':
      sendToUser(p.recipientId!, 'call:answered', { callId: p.callId, answer: p.answer });
      break;
    case 'call:ice':
      sendToUser(p.recipientId!, 'call:ice', { callId: p.callId, candidate: p.candidate });
      break;
    case 'call:end':{
      sendToUser(p.recipientId!, 'call:ended', { callId: p.callId });
      // Log call to database
      if (p.recipientId) {
        execute(
          `INSERT INTO call_logs (id, initiator_id, recipient_id, call_type,
             started_at, answered_at, ended_at, duration_seconds, end_reason)
           VALUES ($1, $2, $3, $4, $5, $6, NOW(), $7, $8)
           ON CONFLICT DO NOTHING`,
          [
            p.callId || crypto.randomUUID(),
            ws.userId,
            p.recipientId,
            p.videoEnabled ? 'video' : 'audio',
            p.startedAt ? new Date(p.startedAt) : new Date(),
            p.answeredAt ? new Date(p.answeredAt) : null,
            p.durationSeconds ?? null,
            p.endReason ?? 'completed',
          ],
        ).catch((err) => logger.error({ err }, 'call:end log error'));
      }
      break;
    }
  }
}

// Phase 10: Server-side silence_unknown_callers enforcement
async function handleCallInitiate(ws: AuthenticatedWs, p: CallPayload): Promise<void> {
  if (!p.recipientId) return;

  // Check if recipient has silence_unknown_callers enabled
  const recipientRows = await query<{ silence_unknown_callers: boolean }>(
    `SELECT silence_unknown_callers FROM users WHERE id = $1`,
    [p.recipientId],
  );

  if (recipientRows.length && recipientRows[0].silence_unknown_callers) {
    // Check if caller is in recipient's contacts
    const contactRows = await query<{ owner_id: string }>(
      `SELECT owner_id FROM contacts WHERE owner_id = $1 AND contact_user_id = $2`,
      [p.recipientId, ws.userId],
    );
    if (!contactRows.length) {
      // Caller is unknown — silently suppress
      send(ws, 'call:silenced', { callId: p.callId, reason: 'unknown_caller' });
      return;
    }
  }

  const iceServers = turnService.getIceServers(ws.userId);
  send(ws, 'call:ice-config', { iceServers });
  sendToUser(p.recipientId, 'call:incoming', {
    callId: p.callId,
    callerId: ws.userId,
    offer: p.offer,
    videoEnabled: p.videoEnabled ?? false,
  });
}
