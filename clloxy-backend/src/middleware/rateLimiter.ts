import rateLimit from 'express-rate-limit';
import { Ratelimit } from '@upstash/ratelimit';
import { RequestHandler, Request, Response, NextFunction } from 'express';
import { getRedis } from '../config/redis';
import { env } from '../config/env';

function buildRedisLimiter(limiter: Ratelimit, keyFn: (req: Request) => string): RequestHandler {
  return async (req, res, next) => {
    try {
      const key = keyFn(req);
      const { success, limit, remaining, reset } = await limiter.limit(key);
      res.setHeader('RateLimit-Limit', limit);
      res.setHeader('RateLimit-Remaining', remaining);
      res.setHeader('RateLimit-Reset', new Date(reset).toUTCString());
      if (!success) {
        res.status(429).json({ error: 'Too many requests, please try again later.' });
        return;
      }
      next();
    } catch {
      // Redis error — fail open so a Redis outage doesn't block all traffic
      next();
    }
  };
}

// Global: 100 req / 15 min per IP
export const globalRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const limiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(parseInt(env.RATE_LIMIT_MAX_REQUESTS), '15 m'),
      prefix: 'rl:global',
    });
    return buildRedisLimiter(limiter, (req) => req.ip ?? 'unknown');
  }
  return rateLimit({
    windowMs: parseInt(env.RATE_LIMIT_WINDOW_MS),
    max: parseInt(env.RATE_LIMIT_MAX_REQUESTS),
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many requests, please try again later.' },
  });
})();

// Auth endpoints: 10 req / 15 min per IP
export const authRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const limiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(10, '15 m'),
      prefix: 'rl:auth',
    });
    return buildRedisLimiter(limiter, (req) => req.ip ?? 'unknown');
  }
  return rateLimit({
    windowMs: 15 * 60 * 1000,
    max: 10,
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many authentication attempts, please try again later.' },
    skipSuccessfulRequests: true,
  });
})();

// Pre-key bundle fetch: 60 req / hour per IP + 20 req / hour per target user.
// Prevents an attacker draining another user's one-time pre-keys (OTK exhaustion attack).
// After OTKs run out, new sessions fall back to the signed pre-key only (no forward secrecy).
export const preKeyBundleRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const ipLimiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(60, '1 h'),
      prefix: 'rl:prekey:ip',
    });
    const targetLimiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(20, '1 h'),
      prefix: 'rl:prekey:target',
    });
    return async (req: Request, res: Response, next: NextFunction) => {
      try {
        const ip = req.ip ?? 'unknown';
        const { success: ipOk } = await ipLimiter.limit(ip);
        if (!ipOk) {
          res.status(429).json({ error: 'Too many pre-key requests. Try again later.' });
          return;
        }
        // req.params.userId is the target — populated by Express route matching
        const targetId = req.params.userId as string | undefined;
        if (targetId) {
          const { success: targetOk } = await targetLimiter.limit(targetId);
          if (!targetOk) {
            res.status(429).json({ error: 'Pre-key bundle temporarily unavailable for this user.' });
            return;
          }
        }
        next();
      } catch {
        next();
      }
    };
  }
  return rateLimit({
    windowMs: 60 * 60 * 1000,
    max: 60,
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many pre-key requests. Try again later.' },
  });
})();

// Device linking: 5 req / hour per authenticated user (QR linking is sensitive)
export const deviceLinkRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const limiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(5, '1 h'),
      prefix: 'rl:device_link',
    });
    return buildRedisLimiter(limiter, (req) => req.user?.sub ?? req.ip ?? 'unknown');
  }
  return rateLimit({
    windowMs: 60 * 60 * 1000,
    max: 5,
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many device linking attempts. Try again later.' },
  });
})();

// Backup operations: 10 req / hour per authenticated user
export const backupRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const limiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(10, '1 h'),
      prefix: 'rl:backup',
    });
    return buildRedisLimiter(limiter, (req) => req.user?.sub ?? req.ip ?? 'unknown');
  }
  return rateLimit({
    windowMs: 60 * 60 * 1000,
    max: 10,
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many backup requests. Try again later.' },
  });
})();

// OTP verify: 5 attempts / 5 min per IP AND per phone number (defeats VPN rotation)
export const otpVerifyRateLimiter: RequestHandler = (() => {
  const redis = getRedis();
  if (redis) {
    const ipLimiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(5, '5 m'),
      prefix: 'rl:otp:ip',
    });
    const phoneLimiter = new Ratelimit({
      redis,
      limiter: Ratelimit.slidingWindow(5, '5 m'),
      prefix: 'rl:otp:phone',
    });
    return async (req: Request, res: Response, next: NextFunction) => {
      try {
        const ipKey = req.ip ?? 'unknown';
        const { success: ipOk } = await ipLimiter.limit(ipKey);
        if (!ipOk) {
          res.status(429).json({ error: 'Too many OTP attempts. Wait 5 minutes.' });
          return;
        }
        const phone = (req.body as Record<string, unknown>)?.phone as string | undefined;
        if (phone) {
          const { success: phoneOk } = await phoneLimiter.limit(phone);
          if (!phoneOk) {
            res.status(429).json({ error: 'Too many OTP attempts for this number. Wait 5 minutes.' });
            return;
          }
        }
        next();
      } catch {
        next();
      }
    };
  }
  return rateLimit({
    windowMs: 5 * 60 * 1000,
    max: 5,
    standardHeaders: true,
    legacyHeaders: false,
    message: { error: 'Too many OTP attempts. Wait 5 minutes.' },
    skipSuccessfulRequests: true,
  });
})();
