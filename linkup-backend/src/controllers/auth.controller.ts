import { Request, Response } from 'express';
import { z } from 'zod';
import { authService } from '../services/auth.service';
import { otpService } from '../services/otp.service';
import { emailService } from '../services/email.service';

const phoneSchema = z.string().regex(/^\+[1-9]\d{1,14}$/, 'Phone must be E.164 format');

const requestOtpSchema = z.object({
  phone: phoneSchema,
  displayName: z.string().min(1).max(50).optional(),
  purpose: z.enum(['REGISTER', 'LOGIN']),
  deviceId: z.string().uuid().optional(),
});

const verifyOtpSchema = z.object({
  phone: phoneSchema,
  code: z.string().length(6).regex(/^\d{6}$/),
  purpose: z.enum(['REGISTER', 'LOGIN']),
  displayName: z.string().min(1).max(50).nullish(), // Required when purpose=REGISTER
  deviceId: z.string().uuid().optional(),
  email: z.string().email().optional(),
});

const refreshSchema = z.object({ refreshToken: z.string().min(1) });
const logoutSchema = z.object({ refreshToken: z.string().min(1) });

export const authController = {
  // Step 1: Send OTP (works for both register and login)
  async requestOtp(req: Request, res: Response): Promise<void> {
    const parse = requestOtpSchema.safeParse(req.body);
    if (!parse.success) {
      console.error('[DEBUG] OTP request body:', JSON.stringify(req.body));
      console.error('[DEBUG] OTP request Zod errors:', JSON.stringify(parse.error.format()));
      res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
      return;
    }
    console.log('[DEBUG] OTP request phone:', parse.data.phone);
    try {
      await otpService.sendOtp(parse.data.phone, parse.data.purpose);
      res.status(200).json({ message: 'OTP sent' });
    } catch (err) {
      console.error('OTP send error:', err);
      res.status(500).json({ error: 'Failed to send OTP' });
    }
  },

  // Step 2: Verify OTP and issue tokens
  async verifyOtp(req: Request, res: Response): Promise<void> {
    const parse = verifyOtpSchema.safeParse(req.body);
    if (!parse.success) {
      console.error('[DEBUG] OTP verify body:', JSON.stringify(req.body));
      console.error('[DEBUG] Zod errors:', JSON.stringify(parse.error.format()));
      res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
      return;
    }

    const { phone, code, purpose, displayName, deviceId, email } = parse.data;

    const result = await otpService.verifyOtp(phone, code, purpose);
    if (!result.ok) {
      if (result.reason === 'LOCKED_OUT') {
        res.status(429).json({ error: 'Too many attempts. Try again later.', retryAfter: result.retryAfter });
      } else {
        res.status(401).json({ error: 'Invalid or expired OTP' });
      }
      return;
    }

    try {
      if (purpose === 'REGISTER') {
        if (!displayName) {
          res.status(400).json({ error: 'displayName required for registration' });
          return;
        }
        try {
          await authService.registerUser(phone, displayName);
        } catch (err) {
          if (err instanceof Error && err.message === 'USER_ALREADY_EXISTS') {
            // User exists — treat as login (idempotent)
          } else throw err;
        }
        // Send welcome email if an email address was provided
        if (email) {
          emailService.sendWelcome(email, displayName).catch((err) =>
            console.error('[Email] Failed to send welcome email:', err),
          );
        }
      }

      if (purpose === 'LOGIN' && email) {
        const deviceInfo = (req.headers['user-agent'] ?? 'Unknown device').slice(0, 120);
        const ipAddress = req.ip ?? 'Unknown';
        emailService.sendSecurityAlert(email, deviceInfo, ipAddress).catch((err) =>
          console.error('[Email] Failed to send security alert email:', err),
        );
      }

      const { tokens, userId } = await authService.issueTokens(phone, deviceId, req.ip);
      res.status(200).json({ ...tokens, userId });
    } catch (err) {
      if (err instanceof Error && err.message === 'USER_NOT_FOUND') {
        res.status(404).json({ error: 'Phone not registered. Use purpose=REGISTER first.' });
      } else {
        console.error('Verify OTP error:', err);
        res.status(500).json({ error: 'Internal server error' });
      }
    }
  },

  async refresh(req: Request, res: Response): Promise<void> {
    const parse = refreshSchema.safeParse(req.body);
    if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }
    try {
      const tokens = await authService.refreshTokens(parse.data.refreshToken, req.ip);
      res.status(200).json(tokens);
    } catch (err) {
      if (err instanceof Error) {
        if (err.message === 'REFRESH_TOKEN_REUSE_DETECTED')
          res.status(401).json({ error: 'Token reuse detected. All sessions revoked.' });
        else if (err.message === 'INVALID_REFRESH_TOKEN')
          res.status(401).json({ error: 'Invalid refresh token' });
        else res.status(500).json({ error: 'Internal server error' });
      }
    }
  },

  async logout(req: Request, res: Response): Promise<void> {
    const parse = logoutSchema.safeParse(req.body);
    if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }
    try { await authService.logout(parse.data.refreshToken); } catch { /* silent */ }
    res.status(204).send();
  },

  async logoutAll(req: Request, res: Response): Promise<void> {
    if (!req.user) { res.status(401).json({ error: 'Unauthorized' }); return; }
    try {
      await authService.logoutAll(req.user.sub);
      res.status(204).send();
    } catch (err) {
      console.error('Logout all error:', err);
      res.status(500).json({ error: 'Internal server error' });
    }
  },
};
