import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { deviceService } from '../services/device.service';

const router = Router();

// All device routes require authentication
router.use(authenticate);

const registerDeviceSchema = z.object({
  registrationId: z.number().int().positive(),
  identityKeyPublic: z.string().min(1), // base64
  signedPreKeyId: z.number().int().positive(),
  signedPreKeyPublic: z.string().min(1), // base64
  signedPreKeySignature: z.string().min(1), // base64
  oneTimePreKeys: z.array(
    z.object({
      keyId: z.number().int().positive(),
      publicKey: z.string().min(1),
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
    console.error('Device registration error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.get('/:userId/prekey-bundle', async (req, res) => {
  try {
    const bundle = await deviceService.getPreKeyBundle(req.params.userId);
    if (!bundle) {
      res.status(404).json({ error: 'Device not found' });
      return;
    }
    res.json(bundle);
  } catch (err) {
    console.error('PreKey bundle error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.post('/prekeys/replenish', async (req, res) => {
  const schema = z.object({
    keys: z.array(z.object({
      keyId: z.number(),
      publicKey: z.string(),
    })),
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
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
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.get('/prekeys/count', async (req, res) => {
  try {
    const count = await deviceService.getPreKeyCount(req.user!.deviceId);
    res.json({ count });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
