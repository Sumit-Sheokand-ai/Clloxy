import { send, sendToUser, AuthenticatedWs } from '../server';
import { query, execute } from '../../db/connection';
import { logger } from '../../config/logger';

interface StatusReactPayload {
  statusId: string;
  emoji: string;
}

interface StatusUnreactPayload {
  statusId: string;
}

export function registerStatusHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  if (type === 'status:react') {
    handleStatusReact(ws, payload as StatusReactPayload).catch((err) =>
      logger.error({ err }, 'status:react error'),
    );
  } else if (type === 'status:unreact') {
    handleStatusUnreact(ws, payload as StatusUnreactPayload).catch((err) =>
      logger.error({ err }, 'status:unreact error'),
    );
  }
}

async function handleStatusReact(ws: AuthenticatedWs, p: StatusReactPayload): Promise<void> {
  const rows = await query<{ user_id: string }>(
    `SELECT user_id FROM user_status WHERE id = $1 AND expires_at > NOW()`,
    [p.statusId],
  );
  if (!rows.length) {
    send(ws, 'error', { message: 'Status not found or expired' });
    return;
  }

  await execute(
    `INSERT INTO status_reactions (status_id, reactor_id, emoji)
     VALUES ($1, $2, $3)
     ON CONFLICT (status_id, reactor_id) DO UPDATE SET emoji = EXCLUDED.emoji, reacted_at = NOW()`,
    [p.statusId, ws.userId, p.emoji],
  );

  // Notify status owner
  sendToUser(rows[0].user_id, 'status:reaction', {
    statusId: p.statusId,
    reactorId: ws.userId,
    emoji: p.emoji,
  });

  send(ws, 'status:react:ack', { statusId: p.statusId });
}

async function handleStatusUnreact(ws: AuthenticatedWs, p: StatusUnreactPayload): Promise<void> {
  const rows = await query<{ user_id: string }>(
    `SELECT user_id FROM user_status WHERE id = $1`,
    [p.statusId],
  );

  await execute(
    `DELETE FROM status_reactions WHERE status_id = $1 AND reactor_id = $2`,
    [p.statusId, ws.userId],
  );

  if (rows.length) {
    sendToUser(rows[0].user_id, 'status:reaction:removed', {
      statusId: p.statusId,
      reactorId: ws.userId,
    });
  }

  send(ws, 'status:unreact:ack', { statusId: p.statusId });
}
