import { WebSocketServer, WebSocket } from 'ws';
import { IncomingMessage, Server as HttpServer } from 'http';
import { query, execute } from '../db/connection';
import { getRedis } from '../config/redis';
import { AuthPayload } from '../middleware/authenticate';
import { registerMessageHandlers } from './handlers/message.handler';
import { registerCallHandlers } from './handlers/call.handler';
import { registerPresenceHandlers } from './handlers/presence.handler';
import { registerStatusHandlers } from './handlers/status.handler';
import { registerLocationHandlers } from './handlers/location.handler';
import { registerChannelHandlers } from './handlers/channel.handler';
import { logger } from '../config/logger';

export interface AuthenticatedWs extends WebSocket {
  user: AuthPayload;
  userId: string;
  isAlive: boolean;
}

// userId -> Set of connected sockets
export const userSockets = new Map<string, Set<AuthenticatedWs>>();

export function send(ws: WebSocket, type: string, payload: unknown): void {
  if (ws.readyState === WebSocket.OPEN) {
    ws.send(JSON.stringify({ type, payload }));
  }
}

export function sendToUser(userId: string, type: string, payload: unknown): void {
  userSockets.get(userId)?.forEach((ws) => send(ws, type, payload));
}

export function initWebSocketServer(httpServer: HttpServer): WebSocketServer {
  const wss = new WebSocketServer({ server: httpServer, path: '/ws' });

  // Heartbeat — detect dead connections every 30 seconds
  const heartbeat = setInterval(() => {
    wss.clients.forEach((ws) => {
      const aws = ws as AuthenticatedWs;
      if (!aws.isAlive) { ws.terminate(); return; }
      aws.isAlive = false;
      ws.ping();
    });
  }, 30_000);

  wss.on('close', () => clearInterval(heartbeat));

  wss.on('connection', (ws: WebSocket, req: IncomingMessage) => {
    handleConnection(ws as AuthenticatedWs, req).catch((err) => {
      logger.error({ err }, '[WS] Connection setup error');
      ws.close(4001, 'Server error');
    });
  });

  return wss;
}

async function handleConnection(ws: AuthenticatedWs, req: IncomingMessage): Promise<void> {
  // Client sends ticket as Sec-WebSocket-Protocol header (avoids JWT in URL / access logs)
  const protocol = req.headers['sec-websocket-protocol'];
  const ticketId = Array.isArray(protocol)
    ? protocol[0]?.trim()
    : protocol?.split(',')[0]?.trim();

  if (!ticketId) {
    ws.close(4001, 'Authentication required');
    return;
  }

  // Atomically claim ticket (one-time use, must not be expired)
  const tickets = await query<{ user_id: string; device_id: string }>(
    `UPDATE ws_tickets
     SET used_at = NOW()
     WHERE id = $1 AND used_at IS NULL AND expires_at > NOW()
     RETURNING user_id, device_id`,
    [ticketId],
  );

  if (!tickets.length) {
    ws.close(4001, 'Invalid or expired ticket');
    return;
  }

  const { user_id, device_id } = tickets[0];

  // Build an AuthPayload-compatible object from the ticket data
  const user: AuthPayload = {
    sub: user_id,
    deviceId: device_id,
    jti: ticketId,
    iat: Math.floor(Date.now() / 1000),
    exp: Math.floor(Date.now() / 1000) + 86400,
  };

  ws.user = user;
  ws.userId = user_id;
  ws.isAlive = true;

  // Track connection
  if (!userSockets.has(user_id)) userSockets.set(user_id, new Set());
  userSockets.get(user_id)!.add(ws);

  logger.info({ userId: user_id, deviceId: device_id }, '[WS] Connected');

  // Presence: mark online in Redis with 90-second TTL (heartbeat refreshes it)
  const redis = getRedis();
  if (redis) {
    await redis.set(`presence:${user_id}`, '1', { ex: 90 });
  }

  ws.on('pong', () => {
    ws.isAlive = true;
    // Refresh presence TTL on heartbeat acknowledgement
    if (redis) {
      redis.set(`presence:${user_id}`, '1', { ex: 90 }).catch(() => undefined);
    }
  });

  ws.on('message', (data) => {
    try {
      const msg = JSON.parse(data.toString()) as { type: string; payload: unknown };
      handleMessage(ws, msg.type, msg.payload);
    } catch {
      send(ws, 'error', { message: 'Invalid message format' });
    }
  });

  ws.on('close', () => {
    userSockets.get(user_id)?.delete(ws);
    if (userSockets.get(user_id)?.size === 0) userSockets.delete(user_id);
    logger.info({ userId: user_id }, '[WS] Disconnected');

    // Remove presence key and record last-seen timestamp
    if (redis) {
      redis.del(`presence:${user_id}`).catch(() => undefined);
    }
    execute(`UPDATE users SET last_seen_at = NOW() WHERE id = $1`, [user_id]).catch(() => undefined);
  });

  ws.on('error', (err) => logger.error({ err, userId: user_id }, '[WS] Socket error'));
}

function handleMessage(ws: AuthenticatedWs, type: string, payload: unknown): void {
  if (type.startsWith('message:') || type.startsWith('reaction:') || type.startsWith('group:message:')) {
    registerMessageHandlers(ws, type, payload);
  } else if (type.startsWith('call:')) {
    registerCallHandlers(ws, type, payload);
  } else if (type.startsWith('typing:') || type.startsWith('presence:')) {
    registerPresenceHandlers(ws, type, payload);
  } else if (type.startsWith('status:')) {
    registerStatusHandlers(ws, type, payload);
  } else if (type.startsWith('location:')) {
    registerLocationHandlers(ws, type, payload);
  } else if (type.startsWith('channel:')) {
    registerChannelHandlers(ws, type, payload);
  } else {
    send(ws, 'error', { message: `Unknown message type: ${type}` });
  }
}
