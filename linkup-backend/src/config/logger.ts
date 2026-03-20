import pino from 'pino';
import { env } from './env';

export const logger = pino({
  level: (process.env.LOG_LEVEL ?? 'info'),
  base: { service: 'clloxy-backend', env: env.NODE_ENV },
});
