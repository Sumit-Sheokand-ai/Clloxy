import express from 'express';
import { createServer } from 'http';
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
import { startScheduler, stopScheduler } from './services/scheduler.service';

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

// Root — API status dashboard (dev preview)
app.get('/', (_req, res) => {
  res.setHeader('Content-Security-Policy', "default-src 'none'; style-src 'unsafe-inline'");
  res.setHeader('Content-Type', 'text/html; charset=utf-8');
  res.send(`<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Clloxy API</title>
<style>
  *{box-sizing:border-box;margin:0;padding:0}
  body{background:#0a0a0a;color:#fff;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;min-height:100vh;display:flex;align-items:center;justify-content:center;padding:24px}
  .card{background:#111;border:1px solid #1e1e1e;border-radius:16px;padding:40px;max-width:520px;width:100%}
  .logo{font-size:28px;font-weight:800;background:linear-gradient(135deg,#1a73e8,#42a5f5);-webkit-background-clip:text;-webkit-text-fill-color:transparent;margin-bottom:4px}
  .sub{color:#555;font-size:13px;margin-bottom:32px}
  .badge{display:inline-flex;align-items:center;gap:6px;background:rgba(0,200,150,0.1);border:1px solid rgba(0,200,150,0.25);color:#00c896;font-size:12px;font-weight:600;padding:4px 12px;border-radius:20px;margin-bottom:28px}
  .dot{width:7px;height:7px;border-radius:50%;background:#00c896;animation:pulse 2s infinite}
  @keyframes pulse{0%,100%{opacity:1}50%{opacity:.4}}
  .section-title{color:#444;font-size:11px;font-weight:600;letter-spacing:.8px;text-transform:uppercase;margin-bottom:12px}
  .routes{list-style:none;display:flex;flex-direction:column;gap:6px;margin-bottom:28px}
  .routes li{display:flex;align-items:center;gap:8px}
  .method{font-size:11px;font-weight:700;color:#1a73e8;background:rgba(26,115,232,0.12);padding:2px 7px;border-radius:4px;min-width:40px;text-align:center}
  .path{color:#aaa;font-size:13px;font-family:'SF Mono',Consolas,monospace}
  .divider{border:none;border-top:1px solid #1e1e1e;margin:24px 0}
  .info{display:flex;justify-content:space-between;align-items:center}
  .info span{color:#555;font-size:12px}
  .health-link{color:#1a73e8;font-size:12px;text-decoration:none;padding:5px 12px;border:1px solid rgba(26,115,232,0.3);border-radius:6px}
  .health-link:hover{background:rgba(26,115,232,0.08)}
</style>
</head>
<body>
<div class="card">
  <div class="logo">Clloxy</div>
  <div class="sub">Secure Messaging Backend</div>
  <div class="badge"><span class="dot"></span> Server Running</div>
  <div class="section-title">API Routes</div>
  <ul class="routes">
    <li><span class="method">POST</span><span class="path">/api/auth/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/messages/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/groups/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/users/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/media/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/calls/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/status/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/channels/*</span></li>
    <li><span class="method">ANY</span><span class="path">/api/communities/*</span></li>
    <li><span class="method">WS</span><span class="path">/api/ws/ticket → WebSocket</span></li>
  </ul>
  <hr class="divider">
  <div class="info">
    <span>PORT ${env.PORT} &nbsp;·&nbsp; ${env.NODE_ENV}</span>
    <a class="health-link" href="/health">Health check →</a>
  </div>
</div>
</body>
</html>`);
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
