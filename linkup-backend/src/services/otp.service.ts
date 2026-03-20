import crypto from 'crypto';
import bcrypt from 'bcrypt';
import twilio from 'twilio';
import { env } from '../config/env';
import { query, execute } from '../db/connection';
import { logger } from '../config/logger';

const client = twilio(env.TWILIO_ACCOUNT_SID, env.TWILIO_AUTH_TOKEN);

const MAX_ATTEMPTS = 5;
const BCRYPT_ROUNDS = 10;
const LOCKOUT_DURATION_MS = 30 * 60 * 1000;
const OTP_BODY_TEMPLATE = (code: string, expiry: string) =>
  `Your Clloxy verification code is ${code}. Expires in ${expiry} min. Never share this code.`;

export type OtpVerifyResult =
  | { ok: true }
  | { ok: false; reason: 'INVALID_CODE' | 'EXPIRED' | 'LOCKED_OUT'; retryAfter?: number };

function generateOtp(): string {
  return String(crypto.randomInt(100000, 999999));
}

async function sendSms(to: string, body: string): Promise<void> {
  const from = env.TWILIO_ALPHA_SENDER ?? env.TWILIO_PHONE_NUMBER;
  await client.messages.create({ from, to, body });
}

export const otpService = {
  async sendOtp(phone: string, purpose: 'REGISTER' | 'LOGIN'): Promise<void> {
    const code = generateOtp();
    const codeHash = await bcrypt.hash(code, BCRYPT_ROUNDS);
    const expiresAt = new Date(Date.now() + parseInt(env.OTP_EXPIRY_MINUTES) * 60_000);

    await execute(
      `UPDATE otp_codes SET used_at = NOW() WHERE phone = $1 AND purpose = $2 AND used_at IS NULL`,
      [phone, purpose],
    );

    await execute(
      `INSERT INTO otp_codes (phone, code_hash, purpose, expires_at) VALUES ($1, $2, $3, $4)`,
      [phone, codeHash, purpose, expiresAt],
    );

    await sendSms(phone, OTP_BODY_TEMPLATE(code, env.OTP_EXPIRY_MINUTES));

    if (env.NODE_ENV !== 'production') {
      logger.debug({ phone, purpose }, '[OTP] Sent OTP');
    }
  },

  async verifyOtp(
    phone: string,
    code: string,
    purpose: 'REGISTER' | 'LOGIN',
  ): Promise<OtpVerifyResult> {
    const rows = await query<{
      id: string;
      code_hash: string;
      attempts: number;
      expires_at: Date;
      locked_until: Date | null;
    }>(
      `SELECT id, code_hash, attempts, expires_at, locked_until FROM otp_codes
       WHERE phone = $1 AND purpose = $2 AND used_at IS NULL
       ORDER BY created_at DESC LIMIT 1`,
      [phone, purpose],
    );

    if (!rows.length) return { ok: false, reason: 'INVALID_CODE' };

    const otp = rows[0];
    const now = new Date();

    if (otp.locked_until && now < otp.locked_until) {
      const retryAfter = Math.ceil((otp.locked_until.getTime() - now.getTime()) / 1000);
      return { ok: false, reason: 'LOCKED_OUT', retryAfter };
    }

    if (now > otp.expires_at) {
      await execute(`UPDATE otp_codes SET used_at = NOW() WHERE id = $1`, [otp.id]);
      return { ok: false, reason: 'EXPIRED' };
    }

    if (otp.attempts >= MAX_ATTEMPTS) {
      const lockedUntil = new Date(now.getTime() + LOCKOUT_DURATION_MS);
      await execute(
        `UPDATE otp_codes SET locked_until = $1 WHERE phone = $2 AND purpose = $3 AND used_at IS NULL`,
        [lockedUntil, phone, purpose],
      );
      return { ok: false, reason: 'LOCKED_OUT', retryAfter: LOCKOUT_DURATION_MS / 1000 };
    }

    const matches = await bcrypt.compare(code, otp.code_hash);

    if (matches) {
      await execute(`UPDATE otp_codes SET used_at = NOW() WHERE id = $1`, [otp.id]);
      return { ok: true };
    } else {
      const newAttempts = otp.attempts + 1;
      if (newAttempts >= MAX_ATTEMPTS) {
        const lockedUntil = new Date(now.getTime() + LOCKOUT_DURATION_MS);
        await execute(
          `UPDATE otp_codes SET attempts = $1, locked_until = $2 WHERE id = $3`,
          [newAttempts, lockedUntil, otp.id],
        );
        return { ok: false, reason: 'LOCKED_OUT', retryAfter: LOCKOUT_DURATION_MS / 1000 };
      }
      await execute(`UPDATE otp_codes SET attempts = attempts + 1 WHERE id = $1`, [otp.id]);
      return { ok: false, reason: 'INVALID_CODE' };
    }
  },
};
