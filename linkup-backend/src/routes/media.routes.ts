import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { mediaService } from '../services/media.service';
import { query, execute } from '../db/connection';
import { z } from 'zod';

const router = Router();

const MAX_FILE_SIZE = 100 * 1024 * 1024; // 100 MB

router.post('/upload-url', authenticate, async (req, res) => {
  const parse = z.object({
    mimeType: z.string().default('application/octet-stream'),
    fileSize: z.number().int().positive().max(MAX_FILE_SIZE, 'File exceeds 100 MB limit'),
  }).safeParse(req.body);
  if (!parse.success) {
    const isTooBig = parse.error.issues.some((i) => i.path.includes('fileSize'));
    res.status(isTooBig ? 413 : 400).json({
      error: isTooBig ? 'File too large. Maximum allowed size is 100 MB.' : 'Invalid request',
    });
    return;
  }

  try {
    const { uploadUrl, mediaId, storageKey } = await mediaService.getUploadUrl(
      req.user!.sub,
      parse.data.mimeType,
    );

    await execute(
      `INSERT INTO media_attachments (id, uploader_id, storage_key, encrypted_size, mime_type)
       VALUES ($1, $2, $3, $4, $5)`,
      [mediaId, req.user!.sub, storageKey, parse.data.fileSize, parse.data.mimeType],
    );

    res.json({ uploadUrl, mediaId });
  } catch (err) {
    console.error('Upload URL error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.get('/download-url/:mediaId', authenticate, async (req, res) => {
  try {
    const rows = await query<{ storage_key: string }>(
      `SELECT storage_key FROM media_attachments WHERE id = $1`,
      [req.params.mediaId],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found' }); return; }
    const downloadUrl = await mediaService.getDownloadUrl(rows[0].storage_key);
    res.json({ downloadUrl });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
