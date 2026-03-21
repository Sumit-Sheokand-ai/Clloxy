import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { backupRateLimiter } from '../middleware/rateLimiter';
import { query, execute, insertReturning } from '../db/connection';
import { mediaService } from '../services/media.service';
import { logger } from '../config/logger';
import crypto from 'crypto';

const router = Router();
router.use(authenticate);
router.use(backupRateLimiter);

// POST /api/backup/init — register intent to backup; store key hash for later verification
router.post('/init', async (req, res) => {
  const schema = z.object({
    keyHash: z.string().length(64), // sha256 hex of the user's backup key
    hint: z.string().max(25).optional(),
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed', details: parse.error.format() });
    return;
  }

  const userId = req.user!.sub;

  try {
    // Upsert: one backup record per user (keyed by keyHash change)
    const existing = await query<{ id: string }>(
      `SELECT id FROM backup_records WHERE user_id = $1 ORDER BY created_at DESC LIMIT 1`,
      [userId],
    );

    // Just record the intent; actual backup blob registered in /complete
    const backupId = crypto.randomUUID();
    await execute(
      `INSERT INTO backup_records (id, user_id, storage_key, key_hash)
       VALUES ($1, $2, $3, $4)`,
      [backupId, userId, '', parse.data.keyHash],
    );

    res.json({ backupId });
  } catch (err) {
    logger.error({ err }, 'Backup init error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/backup/upload — get presigned R2 PUT URL for the encrypted backup blob
router.post('/upload', async (req, res) => {
  const userId = req.user!.sub;
  const schema = z.object({ backupId: z.string().uuid() });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'backupId required' }); return; }

  try {
    // Generate signed URL; mediaService assigns its own storageKey
    const { uploadUrl, storageKey } = await mediaService.getUploadUrl(userId, 'application/octet-stream');

    // Store the storage key so /complete and /download can use it
    await execute(
      `UPDATE backup_records SET storage_key = $1 WHERE id = $2 AND user_id = $3`,
      [storageKey, parse.data.backupId, userId],
    );

    res.json({ uploadUrl });
  } catch (err) {
    logger.error({ err }, 'Backup upload error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/backup/complete — mark backup as complete with size
router.post('/complete', async (req, res) => {
  const schema = z.object({
    backupId: z.string().uuid(),
    encryptedSize: z.number().int().positive(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const userId = req.user!.sub;

  try {
    await execute(
      `UPDATE backup_records SET encrypted_size = $1 WHERE id = $2 AND user_id = $3`,
      [parse.data.encryptedSize, parse.data.backupId, userId],
    );
    res.json({ ok: true });
  } catch (err) {
    logger.error({ err }, 'Backup complete error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/backup/info — return latest backup metadata
router.get('/info', async (req, res) => {
  const userId = req.user!.sub;

  try {
    const rows = await query<{
      id: string;
      created_at: Date;
      encrypted_size: number | null;
      key_hash: string | null;
    }>(
      `SELECT id, created_at, encrypted_size, key_hash
       FROM backup_records
       WHERE user_id = $1 AND storage_key != ''
       ORDER BY created_at DESC LIMIT 1`,
      [userId],
    );

    if (!rows.length) {
      res.json({ backup: null });
      return;
    }

    const b = rows[0];
    res.json({
      backup: {
        id: b.id,
        createdAt: b.created_at,
        encryptedSizeBytes: b.encrypted_size,
        hasKeyHash: !!b.key_hash,
      },
    });
  } catch (err) {
    logger.error({ err }, 'Backup info error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/backup/download — get presigned GET URL for latest backup
router.get('/download', async (req, res) => {
  const userId = req.user!.sub;

  try {
    const rows = await query<{ id: string; storage_key: string; key_hash: string | null }>(
      `SELECT id, storage_key, key_hash FROM backup_records
       WHERE user_id = $1 AND storage_key != ''
       ORDER BY created_at DESC LIMIT 1`,
      [userId],
    );

    if (!rows.length) {
      res.status(404).json({ error: 'No backup found' });
      return;
    }

    const downloadUrl = await mediaService.getDownloadUrl(rows[0].storage_key);
    res.json({ downloadUrl, keyHash: rows[0].key_hash });
  } catch (err) {
    logger.error({ err }, 'Backup download error');
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
