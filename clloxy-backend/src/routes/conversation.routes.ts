import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute } from '../db/connection';

const router = Router();
router.use(authenticate);

const settingsSchema = z.object({
  pin: z.boolean().optional(),
  archive: z.boolean().optional(),
  muteUntil: z.string().datetime().nullable().optional(),
  disappearTimerSeconds: z.number().int().min(0).optional(),
  chatColor: z.string().max(20).optional(),
  chatWallpaper: z.string().max(255).optional(),
  // Advanced chat privacy
  blockExport: z.boolean().optional(),
  blockForward: z.boolean().optional(),
  blockScreenshot: z.boolean().optional(),
});

// GET /api/conversations — list all conversations with settings
router.get('/', async (req, res) => {
  const userId = req.user!.sub;

  try {
    const rows = await query<{
      peer_id: string; peer_display_name: string; peer_avatar_url: string | null;
      is_pinned: boolean; is_archived: boolean; is_muted: boolean;
      muted_until: string | null; disappear_timer_seconds: number;
      is_group: boolean; unread_count: string; last_message_at: string | null;
    }>(
      `SELECT
         COALESCE(cs.peer_id::text, '') AS peer_id,
         COALESCE(u.display_name, g.name) AS peer_display_name,
         u.avatar_url AS peer_avatar_url,
         COALESCE(cs.is_pinned,   false) AS is_pinned,
         COALESCE(cs.is_archived, false) AS is_archived,
         COALESCE(cs.is_muted,    false) AS is_muted,
         cs.muted_until,
         COALESCE(cs.disappear_timer_seconds, 0) AS disappear_timer_seconds,
         (g.id IS NOT NULL) AS is_group,
         (SELECT COUNT(*) FROM messages m
          WHERE m.sender_id != $1
            AND m.status != 'READ'
            AND (m.recipient_id = $1 OR m.group_id = g.id)
         ) AS unread_count,
         (SELECT m2.created_at FROM messages m2
          WHERE m2.recipient_id = $1 OR m2.group_id = g.id
          ORDER BY m2.created_at DESC LIMIT 1
         ) AS last_message_at
       FROM conversation_settings cs
       LEFT JOIN users u ON u.id = cs.peer_id
       LEFT JOIN groups_tbl g ON g.id = cs.group_id
       WHERE cs.owner_id = $1
         AND COALESCE(cs.is_archived, false) = false
       ORDER BY cs.is_pinned DESC, last_message_at DESC NULLS LAST`,
      [userId],
    );

    res.json({ conversations: rows });
  } catch (err) {
    console.error('[conversations] list error:', err);
    res.status(500).json({ error: 'Failed to load conversations' });
  }
});

// GET /api/conversations/archived
router.get('/archived', async (req, res) => {
  const userId = req.user!.sub;
  try {
    const rows = await query(
      `SELECT cs.*, u.display_name AS peer_display_name, u.avatar_url AS peer_avatar_url
       FROM conversation_settings cs
       LEFT JOIN users u ON u.id = cs.peer_id
       WHERE cs.owner_id = $1 AND cs.is_archived = true
       ORDER BY cs.updated_at DESC`,
      [userId],
    );
    res.json({ conversations: rows });
  } catch {
    res.status(500).json({ error: 'Failed to load archived' });
  }
});

// PUT /api/conversations/:peerId/settings
router.put('/:peerId/settings', async (req, res) => {
  const userId = req.user!.sub;
  const { peerId } = req.params;

  const parsed = settingsSchema.safeParse(req.body);
  if (!parsed.success) { res.status(400).json({ error: parsed.error.flatten() }); return; }

  const { pin, archive, muteUntil, disappearTimerSeconds, chatColor } = parsed.data;
  const updates: string[] = [];
  const values: unknown[] = [userId, peerId];

  if (pin !== undefined) { updates.push(`is_pinned = $${values.push(pin)}`); }
  if (archive !== undefined) { updates.push(`is_archived = $${values.push(archive)}`); }
  if (muteUntil !== undefined) {
    updates.push(`is_muted = $${values.push(muteUntil !== null)}`);
    updates.push(`muted_until = $${values.push(muteUntil)}`);
  }
  if (disappearTimerSeconds !== undefined) {
    updates.push(`disappear_timer_seconds = $${values.push(disappearTimerSeconds)}`);
  }
  if (chatColor !== undefined)     { updates.push(`chat_color = $${values.push(chatColor)}`); }
  if (parsed.data.chatWallpaper !== undefined)  { updates.push(`chat_wallpaper = $${values.push(parsed.data.chatWallpaper)}`); }
  if (parsed.data.blockExport !== undefined)    { updates.push(`block_export = $${values.push(parsed.data.blockExport)}`); }
  if (parsed.data.blockForward !== undefined)   { updates.push(`block_forward = $${values.push(parsed.data.blockForward)}`); }
  if (parsed.data.blockScreenshot !== undefined){ updates.push(`block_screenshot = $${values.push(parsed.data.blockScreenshot)}`); }

  if (updates.length === 0) { res.json({ ok: true }); return; }
  updates.push(`updated_at = NOW()`);

  try {
    const fieldList = updates.map(u => u.split(' = ')[0]).filter(f => f !== 'updated_at').join(', ');
    const valPlaceholders = values.slice(2).map((_, i) => `$${i + 3}`).join(', ');
    await execute(
      `INSERT INTO conversation_settings (owner_id, peer_id, group_id, ${fieldList}, updated_at)
       VALUES ($1, $2, NULL, ${valPlaceholders}, NOW())
       ON CONFLICT (owner_id, peer_id) WHERE peer_id IS NOT NULL
       DO UPDATE SET ${updates.join(', ')}`,
      values,
    );
    res.json({ ok: true });
  } catch (err) {
    console.error('[conversations] settings error:', err);
    res.status(500).json({ error: 'Failed to update settings' });
  }
});

// DELETE /api/conversations/:peerId — remove conversation settings row
router.delete('/:peerId', async (req, res) => {
  const userId = req.user!.sub;
  try {
    await execute(
      `DELETE FROM conversation_settings WHERE owner_id = $1 AND peer_id = $2`,
      [userId, req.params.peerId],
    );
    res.json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Failed to delete conversation' });
  }
});

export default router;
