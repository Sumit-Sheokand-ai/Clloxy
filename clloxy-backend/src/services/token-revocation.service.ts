import { getRedis } from '../config/redis';

// TTL matches access token expiry (15 min). After that, all tokens from before
// the revocation timestamp will have expired anyway.
const TTL_SECONDS = 15 * 60;

export const tokenRevocationService = {
  async setRevokeAllBefore(userId: string, timestampMs: number): Promise<void> {
    const redis = getRedis();
    if (!redis) return; // graceful degradation when Redis not configured
    await redis.set(`revoke:${userId}`, timestampMs, { ex: TTL_SECONDS });
  },

  async getRevokeAllBefore(userId: string): Promise<number | null> {
    const redis = getRedis();
    if (!redis) return null;
    const val = await redis.get<number>(`revoke:${userId}`);
    return val ?? null;
  },
};
