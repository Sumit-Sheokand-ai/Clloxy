import crypto from 'crypto';
import { env } from '../config/env';

const TURN_TTL_SECONDS = 24 * 60 * 60; // 24 hours

export interface TurnCredentials {
  urls: string[];
  username: string;
  credential: string;
  ttl: number;
}

export function generateTurnCredentials(userId: string): TurnCredentials | null {
  if (!env.TURN_SECRET || !env.TURN_SERVER_URL) {
    console.warn('[TURN] TURN_SECRET / TURN_SERVER_URL not configured — returning no TURN servers');
    return null;
  }

  const timestamp = Math.floor(Date.now() / 1000) + TURN_TTL_SECONDS;
  const username = `${timestamp}:${userId}`;
  const credential = crypto.createHmac('sha1', env.TURN_SECRET).update(username).digest('base64');

  return {
    urls: [env.TURN_SERVER_URL],
    username,
    credential,
    ttl: TURN_TTL_SECONDS,
  };
}

export const turnService = {
  getIceServers(userId: string): TurnCredentials | null {
    return generateTurnCredentials(userId);
  },
};
