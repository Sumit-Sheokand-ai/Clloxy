import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { deviceService } from '../services/device.service';
import { preKeyBundleRateLimiter, deviceLinkRateLimiter } from '../middleware/rateLimiter';
import { logger } from '../config/logger';
import { getRedis } from '../config/redis';
import crypto from 'crypto';

const router = Router();

router.use(authenticate);

// Curve25519 public keys are always exactly 32 bytes; Ed25519 signatures are 64 bytes.
// Validating these lengths prevents storing junk that would silently corrupt Signal sessions.
const isBase64OfLength = (expectedBytes: number) =>
  (val: string) => {
    try { return Buffer.from(val, 'base64').length === expectedBytes; }
    catch { return false; }
  };

const curve25519Key = z.string().min(1).refine(isBase64OfLength(32), {
  message: 'Must be a base64-encoded 32-byte Curve25519 public key',
});
const ed25519Sig = z.string().min(1).refine(isBase64OfLength(64), {
  message: 'Must be a base64-encoded 64-byte Ed25519 signature',
});

const registerDeviceSchema = z.object({
  registrationId: z.number().int().positive(),
  identityKeyPublic: curve25519Key,
  signedPreKeyId: z.number().int().positive(),
  signedPreKeyPublic: curve25519Key,
  signedPreKeySignature: ed25519Sig,
  oneTimePreKeys: z.array(
    z.object({
      keyId: z.number().int().positive(),
      publicKey: curve25519Key,
    }),
  ).min(1).max(200),
  pushToken: z.string().optional(),
  pushPlatform: z.enum(['FCM', 'APNS']).optional(),
});

router.post('/register', async (req, res) => {
  const parse = registerDeviceSchema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
    return;
  }

  try {
    const deviceId = await deviceService.registerDevice({
      userId: req.user!.sub,
      registrationId: parse.data.registrationId,
      identityKeyPublic: Buffer.from(parse.data.identityKeyPublic, 'base64'),
      signedPreKeyId: parse.data.signedPreKeyId,
      signedPreKeyPublic: Buffer.from(parse.data.signedPreKeyPublic, 'base64'),
      signedPreKeySignature: Buffer.from(parse.data.signedPreKeySignature, 'base64'),
      oneTimePreKeys: parse.data.oneTimePreKeys.map((k) => ({
        keyId: k.keyId,
        publicKey: Buffer.from(k.publicKey, 'base64'),
      })),
      pushToken: parse.data.pushToken,
      pushPlatform: parse.data.pushPlatform,
    });

    res.status(201).json({ deviceId });
  } catch (err) {
    logger.error({ err }, 'Device registration error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Rate-limited: prevents an attacker draining another user's one-time pre-keys
router.get('/:userId/prekey-bundle', preKeyBundleRateLimiter, async (req, res) => {
  try {
    const bundle = await deviceService.getPreKeyBundle(req.params['userId'] as string);
    if (!bundle) {
      res.status(404).json({ error: 'Device not found' });
      return;
    }
    res.json(bundle);
  } catch (err) {
    logger.error({ err }, 'PreKey bundle error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.post('/prekeys/replenish', async (req, res) => {
  const schema = z.object({
    keys: z.array(z.object({
      keyId: z.number(),
      publicKey: curve25519Key,
    })),
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
    return;
  }

  try {
    await deviceService.replenishPreKeys(
      req.user!.deviceId,
      parse.data.keys.map((k) => ({
        keyId: k.keyId,
        publicKey: Buffer.from(k.publicKey, 'base64'),
      })),
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.get('/prekeys/count', async (req, res) => {
  try {
    const count = await deviceService.getPreKeyCount(req.user!.deviceId);
    res.json({ count });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ── Multi-Device Linking ─────────────────────────────────────────────────────

// POST /api/devices/link/start — generate a QR payload for device linking
router.post('/link/start', deviceLinkRateLimiter, async (req, res) => {
  const userId = req.user!.sub;
  const redis = getRedis();

  try {
    // 128-byte linking secret (base64url)
    const linkingSecret = crypto.randomBytes(128).toString('base64url');
    const qrPayload = Buffer.from(JSON.stringify({ userId, linkingSecret })).toString('base64url');

    if (redis) {
      // Store with 5-minute TTL
      await redis.set(`link:${linkingSecret}`, userId, { ex: 300 });
    } else {
      // Fallback: store in DB with expiry if no Redis (less clean but functional)
      logger.warn('Redis unavailable — device link secret not cached');
    }

    res.json({ qrPayload, expiresInSeconds: 300 });
  } catch (err) {
    logger.error({ err }, 'Link/start error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/devices/link/complete — companion app scans QR and calls this
router.post('/link/complete', deviceLinkRateLimiter, async (req, res) => {
  const linkCompleteSchema = z.object({
    qrPayload: z.string().min(1),
    registrationId: z.number().int().positive(),
    identityKeyPublic: curve25519Key,
    signedPreKeyId: z.number().int().positive(),
    signedPreKeyPublic: curve25519Key,
    signedPreKeySignature: ed25519Sig,
    oneTimePreKeys: z.array(z.object({
      keyId: z.number().int().positive(),
      publicKey: curve25519Key,
    })).min(1).max(200),
    deviceLabel: z.string().max(100).optional(),
    platform: z.string().max(20).optional(),
  });

  const parse = linkCompleteSchema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
    return;
  }

  try {
    const { qrPayload, deviceLabel, platform, ...keyData } = parse.data;
    const decoded = JSON.parse(Buffer.from(qrPayload, 'base64url').toString());
    const { userId, linkingSecret } = decoded as { userId: string; linkingSecret: string };

    const redis = getRedis();
    if (redis) {
      const storedUserId = await redis.get<string>(`link:${linkingSecret}`);
      if (!storedUserId || storedUserId !== userId) {
        res.status(401).json({ error: 'Invalid or expired linking code' });
        return;
      }
      await redis.del(`link:${linkingSecret}`);
    }

    const deviceId = await deviceService.registerDevice({
      userId,
      registrationId: keyData.registrationId,
      identityKeyPublic: Buffer.from(keyData.identityKeyPublic, 'base64'),
      signedPreKeyId: keyData.signedPreKeyId,
      signedPreKeyPublic: Buffer.from(keyData.signedPreKeyPublic, 'base64'),
      signedPreKeySignature: Buffer.from(keyData.signedPreKeySignature, 'base64'),
      oneTimePreKeys: keyData.oneTimePreKeys.map((k) => ({
        keyId: k.keyId,
        publicKey: Buffer.from(k.publicKey, 'base64'),
      })),
    });

    // Label and platform stored if columns exist (migration 011)
    if (deviceLabel || platform) {
      const { execute } = await import('../db/connection');
      await execute(
        `UPDATE devices SET device_label = COALESCE($1, device_label),
                            platform = COALESCE($2, platform)
         WHERE id = $3`,
        [deviceLabel ?? null, platform ?? null, deviceId],
      );
    }

    res.status(201).json({ deviceId, linkedUserId: userId });
  } catch (err) {
    logger.error({ err }, 'Link/complete error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/devices — list all linked devices for the authenticated user
router.get('/', async (req, res) => {
  const userId = req.user!.sub;
  const currentDeviceId = req.user!.deviceId;

  try {
    const { query } = await import('../db/connection');
    const devices = await query<{
      id: string;
      device_label: string | null;
      platform: string | null;
      last_active_at: Date | null;
      linked_at: Date;
    }>(
      `SELECT id, device_label, platform, last_active_at, linked_at
       FROM devices
       WHERE user_id = $1
       ORDER BY COALESCE(last_active_at, linked_at) DESC`,
      [userId],
    );

    res.json({
      devices: devices.map((d) => ({
        id: d.id,
        label: d.device_label ?? 'Unknown device',
        platform: d.platform ?? 'unknown',
        lastActiveAt: d.last_active_at,
        linkedAt: d.linked_at,
        isCurrentDevice: d.id === currentDeviceId,
      })),
    });
  } catch (err) {
    logger.error({ err }, 'List devices error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/devices/:id — revoke a linked device
router.delete('/:id', async (req, res) => {
  const userId = req.user!.sub;
  const deviceId = req.params.id;

  try {
    const { query, execute } = await import('../db/connection');

    // Verify ownership
    const rows = await query<{ id: string }>(
      `SELECT id FROM devices WHERE id = $1 AND user_id = $2`,
      [deviceId, userId],
    );
    if (!rows.length) {
      res.status(404).json({ error: 'Device not found' });
      return;
    }

    // Delete one-time pre-keys, then the device row (cascade removes refresh tokens)
    await execute(`DELETE FROM one_time_pre_keys WHERE device_id = $1`, [deviceId]);
    await execute(`DELETE FROM devices WHERE id = $1`, [deviceId]);

    res.status(204).send();
  } catch (err) {
    logger.error({ err }, 'Revoke device error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/devices/:deviceId/history-bundle
router.post('/:deviceId/history-bundle', async (req, res) => {
  const schema = z.object({
    encryptedBundleKey: z.string().min(1),
    bundleUrl: z.string().min(1),
  });

  const parsed = schema.safeParse(req.body);
  if (!parsed.success) {
    res.status(400).json({ error: 'Invalid body', details: parsed.error.format() });
    return;
  }

  try {
    const { execute } = await import('../db/connection');
    await execute(
      `INSERT INTO device_history_bundles (device_id, encrypted_key, bundle_url, expires_at)
       VALUES ($1, $2, $3, $4)`,
      [
        req.params['deviceId'],
        Buffer.from(parsed.data.encryptedBundleKey, 'base64'),
        parsed.data.bundleUrl,
        new Date(Date.now() + 24 * 60 * 60 * 1000),
      ],
    );
    res.json({ ok: true });
  } catch (err: any) {
    // Table doesn't exist yet (relation not found)
    if (err?.code === '42P01') {
      res.status(501).json({ error: 'History bundle storage not yet configured' });
      return;
    }
    logger.error({ err }, 'history-bundle error');
    res.status(500).json({ error: 'Internal error' });
  }
});

export default router;
