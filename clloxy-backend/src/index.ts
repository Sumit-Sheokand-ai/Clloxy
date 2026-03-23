import express from 'express';
import { createServer } from 'http';
import path from 'path';
import fs from 'fs';
import helmet from 'helmet';
import cors from 'cors';
import pinoHttp from 'pino-http';
import { env } from './config/env';
import { logger } from './config/logger';
import { initSentry, Sentry } from './config/sentry';
import { getFirebaseApp } from './config/firebase';
import { initPool, closePool, query } from './db/connection';
import { getRedis } from './config/redis';
import { requestId } from './middleware/requestId';
import { globalRateLimiter } from './middleware/rateLimiter';
import { initWebSocketServer } from './websocket/server';
import authRoutes from './routes/auth.routes';
import deviceRoutes from './routes/device.routes';
import messageRoutes from './routes/message.routes';
import groupRoutes from './routes/group.routes';
import mediaRoutes from './routes/media.routes';
import userRoutes from './routes/user.routes';
import wsTicketRoutes from './routes/ws-ticket.routes';
import webhookRoutes from './routes/webhooks.routes';
import statusRoutes from './routes/status.routes';
import callRoutes from './routes/call.routes';
import broadcastRoutes from './routes/broadcast.routes';
import stickerRoutes from './routes/sticker.routes';
import searchRoutes from './routes/search.routes';
import channelRoutes from './routes/channel.routes';
import communityRoutes from './routes/community.routes';
import groupCallRoutes from './routes/groupcall.routes';
import conversationRoutes from './routes/conversation.routes';
import backupRoutes from './routes/backup.routes';
import quickReplyRoutes from './routes/quickreply.routes';
import awayMessageRoutes from './routes/awaymessage.routes';
import chatFolderRoutes from './routes/chatfolder.routes';
import statusAudienceRoutes from './routes/statusaudience.routes';
import { startScheduler, stopScheduler } from './services/scheduler.service';
import catalogRouter from './routes/catalog.routes';

// Initialize error tracking early so it catches startup errors
initSentry();

const app = express();
const httpServer = createServer(app);

// Trust Railway's TLS-terminating proxy so req.protocol and req.ip are accurate
app.set('trust proxy', 1);

// Security headers — explicit CSP: deny everything by default, no framing
app.use(
  helmet({
    contentSecurityPolicy: {
      directives: {
        defaultSrc: ["'none'"],
        frameAncestors: ["'none'"],
      },
    },
  }),
);

// CORS: mobile native requests don't send Origin, so CORS only affects browser/devtools.
// In production, deny all cross-origin browser requests.
const allowedOrigins =
  env.NODE_ENV === 'production'
    ? []
    : ['http://localhost:3000', 'http://localhost:5173', 'http://localhost:8080'];

app.use(
  cors({
    origin: (origin, cb) => {
      if (!origin) return cb(null, true); // native mobile — no Origin header
      if (allowedOrigins.includes(origin)) return cb(null, true);
      cb(new Error(`CORS: origin ${origin} not allowed`));
    },
    credentials: false,
  }),
);

// Request ID header (X-Request-ID) — before HTTP logger so it appears in logs
app.use(requestId);

// Structured HTTP request logging — redact anything that could expose plaintext or identify users
app.use(
  pinoHttp({
    logger,
    redact: [
      'req.headers.authorization',
      'req.body.password',
      'req.body.code',          // OTP codes
      'req.body.ciphertext',    // never log encrypted payloads
      'req.body.phoneHashes',   // contact discovery hashes
      'res.body',               // never log response bodies
    ],
    // Strip sender/recipient IDs from the URL path to reduce metadata in logs.
    // E.g. /api/devices/uuid/prekey-bundle → /api/devices/[id]/prekey-bundle
    customReceivedMessage: (req) =>
      `${req.method} ${req.url?.replace(/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi, '[id]')}`,
    customSuccessMessage: (req, res) =>
      `${req.method} ${req.url?.replace(/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi, '[id]')} ${res.statusCode}`,
    customErrorMessage: (_req, res, err) => `${res.statusCode} ${err.message}`,
  }),
);

app.use(express.json({ limit: '1mb' }));
app.use(globalRateLimiter);

// Serve the Clloxy web app UI — probe multiple paths to handle monorepo layouts
const publicDirCandidates = [
  path.join(__dirname, '..', 'public'),                          // dist/../public  (standard)
  path.join(__dirname, '..', '..', 'public'),                    // dist/../../public
  path.join(process.cwd(), 'public'),                            // cwd/public
  path.join(process.cwd(), 'clloxy-backend', 'public'),         // monorepo root
];
const publicDir = publicDirCandidates.find(p => fs.existsSync(path.join(p, 'index.html')))
  ?? path.join(__dirname, '..', 'public');
logger.info({ publicDir }, 'Serving static files from');

app.use(express.static(publicDir, {
  setHeaders(res) {
    res.setHeader('Content-Security-Policy',
      "default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; img-src 'self' data: https:; connect-src 'self' wss:");
  },
}));

// SPA fallback — serve index.html for any non-API, non-asset GET
app.get('/', (_req, res) => {
  const indexPath = path.join(publicDir, 'index.html');
  if (fs.existsSync(indexPath)) {
    res.setHeader('Content-Security-Policy',
      "default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; img-src 'self' data: https:; connect-src 'self' wss:");
    res.sendFile(indexPath);
  } else {
    res.status(503).json({ error: 'Web UI not available', publicDir });
  }
});

// Routes
app.use('/api/auth', authRoutes);
app.use('/api/devices', deviceRoutes);
app.use('/api/messages', messageRoutes);
app.use('/api/groups', groupRoutes);
app.use('/api/media', mediaRoutes);
app.use('/api/users', userRoutes);
app.use('/api/ws', wsTicketRoutes);
app.use('/api/webhooks', webhookRoutes);
app.use('/api/status', statusRoutes);
app.use('/api/calls', callRoutes);
app.use('/api/broadcast', broadcastRoutes);
app.use('/api/stickers', stickerRoutes);
app.use('/api/search', searchRoutes);
app.use('/api/channels', channelRoutes);
app.use('/api/communities', communityRoutes);
app.use('/api/groups', groupCallRoutes); // phase 9 — group call sub-routes /:id/call/*
app.use('/api/conversations', conversationRoutes);
app.use('/api/backup', backupRoutes);
app.use('/api/quick-replies', quickReplyRoutes);
app.use('/api/away-message', awayMessageRoutes);
app.use('/api/chat-folders', chatFolderRoutes);
app.use('/api/status-audience', statusAudienceRoutes);
app.use('/api/catalog', catalogRouter);

// Enhanced health check — verifies DB and Redis connectivity
app.get('/health', async (_req, res) => {
  const checks: Record<string, boolean> = {};

  try {
    await query('SELECT 1');
    checks.db = true;
  } catch {
    checks.db = false;
  }

  const redis = getRedis();
  if (redis) {
    try {
      await redis.ping();
      checks.redis = true;
    } catch {
      checks.redis = false;
    }
  }

  const healthy = Object.values(checks).every(Boolean);
  res.status(healthy ? 200 : 503).json({
    status: healthy ? 'ok' : 'degraded',
    checks,
    timestamp: new Date().toISOString(),
  });
});

// Sentry error handler (must be before global error handler)
if (env.SENTRY_DSN) {
  Sentry.setupExpressErrorHandler(app);
}

// Global error handler — return JSON, never HTML stack traces
app.use((err: Error, _req: express.Request, res: express.Response, _next: express.NextFunction) => {
  if (err.message?.startsWith('CORS:')) {
    res.status(403).json({ error: 'Forbidden' });
    return;
  }
  logger.error({ err: err.message }, '[Error] Unhandled exception');
  res.status(500).json({ error: 'Internal server error' });
});

// Init Firebase Admin SDK (non-blocking — disabled if creds missing)
getFirebaseApp();

// Start HTTP server immediately so the preview/health pages are always reachable,
// then connect to DB + WebSocket in the background.
const port = parseInt(env.PORT);
const wss = initWebSocketServer(httpServer);

httpServer.listen(port, () => {
  logger.info({ port, env: env.NODE_ENV }, 'Clloxy backend started');
  logger.info('WebSocket endpoint: use POST /api/ws/ticket then connect with Sec-WebSocket-Protocol header');
});

// Graceful shutdown — Railway sends SIGTERM on deploy/scale
function shutdown(signal: string) {
  logger.info({ signal }, 'Shutdown signal received');
  const forceExit = setTimeout(() => {
    logger.error('Forced exit after 10s timeout');
    process.exit(1);
  }, 10_000);
  forceExit.unref();

  stopScheduler();
  wss.close(() => {
    closePool()
      .then(() => {
        logger.info('Shutdown complete');
        process.exit(0);
      })
      .catch((err) => {
        logger.error({ err }, 'Error during shutdown');
        process.exit(1);
      });
  });
}

process.on('SIGTERM', () => shutdown('SIGTERM'));
process.on('SIGINT', () => shutdown('SIGINT'));

// Connect DB + start scheduler after server is already up
initPool()
  .then(() => {
    logger.info('DB pool ready');
    startScheduler();
  })
  .catch((err) => {
    logger.error({ err }, 'DB init failed — API routes requiring DB will return 500 until reconnected');
  });

export { app };
