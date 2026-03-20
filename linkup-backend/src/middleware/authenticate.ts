import { Request, Response, NextFunction } from 'express';
import jwt from 'jsonwebtoken';
import { env } from '../config/env';
import { tokenRevocationService } from '../services/token-revocation.service';

export interface AuthPayload {
  sub: string;    // userId
  deviceId: string;
  jti: string;    // JWT ID (for revocation)
  iat: number;
  exp: number;
}

declare global {
  namespace Express {
    interface Request {
      user?: AuthPayload;
    }
  }
}

export async function authenticate(req: Request, res: Response, next: NextFunction): Promise<void> {
  const authHeader = req.headers.authorization;

  if (!authHeader?.startsWith('Bearer ')) {
    res.status(401).json({ error: 'Missing or malformed Authorization header' });
    return;
  }

  const token = authHeader.slice(7);

  try {
    const payload = jwt.verify(token, env.JWT_SECRET) as AuthPayload;

    // Check if all tokens for this user have been revoked after a logout-all or token reuse event.
    // iat is in seconds; revokeAllBefore is stored in milliseconds.
    const revokeAllBefore = await tokenRevocationService.getRevokeAllBefore(payload.sub);
    if (revokeAllBefore && payload.iat * 1000 < revokeAllBefore) {
      res.status(401).json({ error: 'Token revoked', code: 'TOKEN_REVOKED' });
      return;
    }

    req.user = payload;
    next();
  } catch (err) {
    if (err instanceof jwt.TokenExpiredError) {
      res.status(401).json({ error: 'Token expired', code: 'TOKEN_EXPIRED' });
    } else {
      res.status(401).json({ error: 'Invalid token' });
    }
  }
}
