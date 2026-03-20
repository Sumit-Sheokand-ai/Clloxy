import bcrypt from 'bcrypt';
import crypto from 'crypto';
import jwt from 'jsonwebtoken';
import { query, execute, transaction, PoolClient } from '../db/connection';
import { env } from '../config/env';
import { AuthPayload } from '../middleware/authenticate';
import { tokenRevocationService } from './token-revocation.service';

const BCRYPT_ROUNDS = 12;
const REFRESH_TOKEN_BYTES = 32;
const REFRESH_TOKEN_EXPIRY_DAYS = 30;

export interface TokenPair {
  accessToken: string;
  refreshToken: string;
}

function generateAccessToken(userId: string, deviceId: string): string {
  const payload: Omit<AuthPayload, 'iat' | 'exp'> = {
    sub: userId,
    deviceId,
    jti: crypto.randomUUID(),
  };
  return jwt.sign(payload, env.JWT_SECRET, {
    expiresIn: env.JWT_ACCESS_EXPIRES_IN as jwt.SignOptions['expiresIn'],
  });
}

async function createRefreshToken(
  userId: string,
  deviceId: string | undefined,
  familyId: string,
  ipAddress: string | undefined,
  client?: PoolClient,
): Promise<string> {
  const rawToken = crypto.randomBytes(REFRESH_TOKEN_BYTES).toString('hex');
  const tokenHash = await bcrypt.hash(rawToken, BCRYPT_ROUNDS);
  const expiresAt = new Date();
  expiresAt.setDate(expiresAt.getDate() + REFRESH_TOKEN_EXPIRY_DAYS);

  const sql = `INSERT INTO refresh_tokens (token_hash, user_id, device_id, family_id, expires_at, ip_address)
               VALUES ($1, $2, $3, $4, $5, $6)`;
  const params = [tokenHash, userId, deviceId ?? null, familyId, expiresAt, ipAddress ?? null];

  if (client) {
    await client.query(sql, params);
  } else {
    await execute(sql, params);
  }

  return rawToken;
}

export const authService = {
  async registerUser(phone: string, displayName: string): Promise<{ userId: string }> {
    const existing = await query<{ id: string }>(
      `SELECT id FROM users WHERE phone = $1`, [phone],
    );
    if (existing.length) throw new Error('USER_ALREADY_EXISTS');

    const phoneHash = crypto.createHash('sha256').update(phone).digest('hex');
    const rows = await query<{ id: string }>(
      `INSERT INTO users (phone, display_name, phone_hash) VALUES ($1, $2, $3) RETURNING id`,
      [phone, displayName, phoneHash],
    );
    return { userId: rows[0].id };
  },

  async issueTokens(
    phone: string,
    deviceId?: string,
    ipAddress?: string,
  ): Promise<{ tokens: TokenPair; userId: string }> {
    const rows = await query<{ id: string }>(
      `SELECT id FROM users WHERE phone = $1`, [phone],
    );
    if (!rows.length) throw new Error('USER_NOT_FOUND');

    const userId = rows[0].id;
    const familyId = crypto.randomUUID();
    const resolvedDeviceId = deviceId ?? crypto.randomUUID();
    const accessToken = generateAccessToken(userId, resolvedDeviceId);
    const refreshToken = await createRefreshToken(userId, resolvedDeviceId, familyId, ipAddress);

    return { tokens: { accessToken, refreshToken }, userId };
  },

  async refreshTokens(rawRefreshToken: string, ipAddress?: string): Promise<TokenPair> {
    const rows = await query<{
      id: string; token_hash: string; user_id: string;
      device_id: string | null; family_id: string; issued_at: Date;
    }>(
      `SELECT id, token_hash, user_id, device_id, family_id, issued_at
       FROM refresh_tokens
       WHERE revoked_at IS NULL AND expires_at > NOW()
       ORDER BY issued_at DESC LIMIT 1000`,
    );

    let matched: (typeof rows)[0] | null = null;
    for (const row of rows) {
      if (await bcrypt.compare(rawRefreshToken, row.token_hash)) {
        matched = row;
        break;
      }
    }
    if (!matched) throw new Error('INVALID_REFRESH_TOKEN');

    // Reuse detection
    const newer = await query<{ id: string }>(
      `SELECT id FROM refresh_tokens WHERE family_id = $1 AND issued_at > $2 LIMIT 1`,
      [matched.family_id, matched.issued_at],
    );
    if (newer.length) {
      await execute(
        `UPDATE refresh_tokens SET revoked_at = NOW() WHERE family_id = $1`,
        [matched.family_id],
      );
      // Revoke all live access tokens for this user immediately
      await tokenRevocationService.setRevokeAllBefore(matched.user_id, Date.now());
      throw new Error('REFRESH_TOKEN_REUSE_DETECTED');
    }

    // Atomic rotation
    let newAccess = '';
    let newRefresh = '';

    await transaction(async (client) => {
      await client.query(
        `UPDATE refresh_tokens SET revoked_at = NOW() WHERE id = $1`,
        [matched!.id],
      );
      newAccess = generateAccessToken(matched!.user_id, matched!.device_id ?? '');
      newRefresh = await createRefreshToken(
        matched!.user_id, matched!.device_id ?? undefined,
        matched!.family_id, ipAddress, client,
      );
    });

    return { accessToken: newAccess, refreshToken: newRefresh };
  },

  async logout(rawRefreshToken: string): Promise<void> {
    const rows = await query<{ id: string; token_hash: string }>(
      `SELECT id, token_hash FROM refresh_tokens WHERE revoked_at IS NULL`,
    );
    for (const row of rows) {
      if (await bcrypt.compare(rawRefreshToken, row.token_hash)) {
        await execute(
          `UPDATE refresh_tokens SET revoked_at = NOW() WHERE id = $1`, [row.id],
        );
        return;
      }
    }
  },

  async logoutAll(userId: string): Promise<void> {
    await execute(
      `UPDATE refresh_tokens SET revoked_at = NOW() WHERE user_id = $1 AND revoked_at IS NULL`,
      [userId],
    );
    // Immediately invalidate all live access tokens — no waiting for 15m expiry
    await tokenRevocationService.setRevokeAllBefore(userId, Date.now());
  },
};
