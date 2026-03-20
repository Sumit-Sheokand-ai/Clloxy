import { WebSocketServer, WebSocket } from 'ws';
import { IncomingMessage, Server as HttpServer } from 'http';
import jwt from 'jsonwebtoken';
import { env } from '../config/env';
import { AuthPayload } from '../middleware/authenticate';
import { registerMessageHandlers } from './handlers/message.handler';
import { registerCallHandlers } from './handlers/call.handler';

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

  // Heartbeat — detect dead connections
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
    // Extract token from query string: /ws?token=...
    const url = new URL(req.url ?? '', `http://${req.headers.host}`);
    const token = url.searchParams.get('token');

    if (!token) {
      ws.close(4001, 'Authentication required');
      return;
    }

    let user: AuthPayload;
    try {
      user = jwt.verify(token, env.JWT_SECRET) as AuthPayload;
    } catch {
      ws.close(4001, 'Invalid token');
      return;
    }

    const aws = ws as AuthenticatedWs;
    aws.user = user;
    aws.userId = user.sub;
    aws.isAlive = true;

    // Track connection
    if (!userSockets.has(user.sub)) userSockets.set(user.sub, new Set());
    userSockets.get(user.sub)!.add(aws);

    console.log(`[WS] Connected: ${user.sub} (device: ${user.deviceId})`);

    ws.on('pong', () => { aws.isAlive = true; });

    ws.on('message', (data) => {
      try {
        const msg = JSON.parse(data.toString()) as { type: string; payload: unknown };
        handleMessage(aws, msg.type, msg.payload);
      } catch {
        send(ws, 'error', { message: 'Invalid message format' });
      }
    });

    ws.on('close', () => {
      userSockets.get(user.sub)?.delete(aws);
      if (userSockets.get(user.sub)?.size === 0) userSockets.delete(user.sub);
      console.log(`[WS] Disconnected: ${user.sub}`);
    });

    ws.on('error', (err) => console.error(`[WS] Error for ${user.sub}:`, err));
  });

  return wss;
}

function handleMessage(ws: AuthenticatedWs, type: string, payload: unknown): void {
  if (type.startsWith('message:')) registerMessageHandlers(ws, type, payload);
  else if (type.startsWith('call:')) registerCallHandlers(ws, type, payload);
  else send(ws, 'error', { message: `Unknown message type: ${type}` });
}
