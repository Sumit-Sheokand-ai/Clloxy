import express from 'express';
import { createServer } from 'http';
import helmet from 'helmet';
import cors from 'cors';
import { env } from './config/env';
import { getFirebaseApp } from './config/firebase';
import { initPool } from './db/connection';
import { globalRateLimiter } from './middleware/rateLimiter';
import { initWebSocketServer } from './websocket/server';
import authRoutes from './routes/auth.routes';
import deviceRoutes from './routes/device.routes';
import messageRoutes from './routes/message.routes';
import groupRoutes from './routes/group.routes';
import mediaRoutes from './routes/media.routes';
import userRoutes from './routes/user.routes';

const app = express();
const httpServer = createServer(app);

app.use(helmet());
// CORS: mobile native requests don't send Origin, so CORS only affects browser/devtools.
// In production, deny all cross-origin browser requests.
// In development, allow localhost origins for testing.
const allowedOrigins =
  env.NODE_ENV === 'production'
    ? []
    : ['http://localhost:3000', 'http://localhost:5173', 'http://localhost:8080'];
app.use(
  cors({
    origin: (origin, cb) => {
      // Native mobile requests send no Origin — always allow.
      if (!origin) return cb(null, true);
      if (allowedOrigins.includes(origin)) return cb(null, true);
      cb(new Error(`CORS: origin ${origin} not allowed`));
    },
    credentials: false,
  }),
);
app.use(express.json({ limit: '1mb' }));
app.use(globalRateLimiter);

app.use('/api/auth', authRoutes);
app.use('/api/devices', deviceRoutes);
app.use('/api/messages', messageRoutes);
app.use('/api/groups', groupRoutes);
app.use('/api/media', mediaRoutes);
app.use('/api/users', userRoutes);

app.get('/health', (_req, res) => {
  res.json({ status: 'ok', timestamp: new Date().toISOString() });
});

// Global error handler — return JSON instead of HTML stack traces
app.use((err: Error, _req: express.Request, res: express.Response, _next: express.NextFunction) => {
  if (err.message?.startsWith('CORS:')) {
    res.status(403).json({ error: 'Forbidden' });
    return;
  }
  if (env.NODE_ENV !== 'production') {
    console.error('[Error]', err.message);
  }
  res.status(500).json({ error: 'Internal server error' });
});

// Init Firebase Admin SDK (non-blocking — disabled if creds missing)
getFirebaseApp();

// Init DB pool then start server
initPool().then(() => {
  const wss = initWebSocketServer(httpServer);
  const port = parseInt(env.PORT);
  httpServer.listen(port, () => {
    console.log(`Clloxy backend on port ${port} (${env.NODE_ENV})`);
    console.log(`WebSocket endpoint: ws://localhost:${port}/ws?token=<jwt>`);
  });
}).catch((err) => {
  console.error('Failed to initialize DB:', err);
  process.exit(1);
});

export { app };
