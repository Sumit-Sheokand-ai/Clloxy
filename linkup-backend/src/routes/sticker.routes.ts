import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';

const router = Router();
router.use(authenticate);

// GET /api/stickers/packs — list all sticker packs
router.get('/packs', async (_req, res) => {
  try {
    const packs = await query<{ id: string; name: string; thumbnail_url: string | null }>(
      `SELECT id, name, thumbnail_url FROM sticker_packs ORDER BY name`,
      [],
    );
    res.json({ packs });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/stickers/packs/:id/stickers — get stickers in a pack
router.get('/packs/:id/stickers', async (req, res) => {
  try {
    const stickers = await query<{ id: string; file_url: string; emoji: string | null }>(
      `SELECT id, file_url, emoji FROM stickers WHERE pack_id = $1 ORDER BY id`,
      [req.params.id],
    );
    res.json({ stickers });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/stickers/packs/:id/install — install a sticker pack
router.post('/packs/:id/install', async (req, res) => {
  try {
    await execute(
      `INSERT INTO user_sticker_packs (user_id, pack_id) VALUES ($1, $2) ON CONFLICT DO NOTHING`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/stickers/packs/:id/install — uninstall a sticker pack
router.delete('/packs/:id/install', async (req, res) => {
  try {
    await execute(
      `DELETE FROM user_sticker_packs WHERE user_id = $1 AND pack_id = $2`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/stickers/my-packs — list installed packs with stickers
router.get('/my-packs', async (req, res) => {
  try {
    const packs = await query<{ id: string; name: string; thumbnail_url: string | null }>(
      `SELECT sp.id, sp.name, sp.thumbnail_url
       FROM sticker_packs sp
       JOIN user_sticker_packs usp ON usp.pack_id = sp.id AND usp.user_id = $1
       ORDER BY usp.installed_at DESC`,
      [req.user!.sub],
    );
    const packsWithStickers = await Promise.all(
      packs.map(async (pack) => {
        const stickers = await query<{ id: string; file_url: string; emoji: string | null }>(
          `SELECT id, file_url, emoji FROM stickers WHERE pack_id = $1 ORDER BY id`,
          [pack.id],
        );
        return { ...pack, stickers };
      }),
    );
    res.json({ packs: packsWithStickers });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
