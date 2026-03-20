import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { deviceService } from '../services/device.service';
import { preKeyBundleRateLimiter } from '../middleware/rateLimiter';
import { logger } from '../config/logger';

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

export default router;
