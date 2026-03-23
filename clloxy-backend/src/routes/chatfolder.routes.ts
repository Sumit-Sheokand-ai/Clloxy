import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, insertReturning } from '../db/connection';

const router = Router();
router.use(authenticate);

// GET /api/chat-folders — list user's folders
router.get('/', async (req, res) => {
  try {
    const folders = await query<{
      id: string; name: string; filter_type: string; sort_order: number;
      conversation_ids: string[]; created_at: Date;
    }>(
      `SELECT id, name, filter_type, sort_order, conversation_ids, created_at
       FROM chat_folders WHERE user_id = $1 ORDER BY sort_order ASC, created_at ASC`,
      [req.user!.sub],
    );
    res.json({ folders });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/chat-folders — create a new custom folder
router.post('/', async (req, res) => {
  const schema = z.object({
    name:            z.string().min(1).max(60),
    filterType:      z.enum(['UNREAD', 'FAVORITES', 'GROUPS', 'CUSTOM']).default('CUSTOM'),
    conversationIds: z.array(z.string().uuid()).default([]),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const id = await insertReturning(
      `INSERT INTO chat_folders (user_id, name, filter_type, conversation_ids)
       VALUES ($1, $2, $3, $4) RETURNING id`,
      [req.user!.sub, parse.data.name, parse.data.filterType, parse.data.conversationIds],
    );
    res.status(201).json({ id });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/chat-folders/:id — update a folder
router.put('/:id', async (req, res) => {
  const schema = z.object({
    name:            z.string().min(1).max(60).optional(),
    sortOrder:       z.number().int().min(0).optional(),
    conversationIds: z.array(z.string().uuid()).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const sets: string[] = ['updated_at = NOW()'];
  const vals: unknown[] = [req.user!.sub, req.params.id];
  let i = 3;
  if (parse.data.name !== undefined)            { sets.push(`name = $${i++}`);             vals.push(parse.data.name); }
  if (parse.data.sortOrder !== undefined)       { sets.push(`sort_order = $${i++}`);       vals.push(parse.data.sortOrder); }
  if (parse.data.conversationIds !== undefined) { sets.push(`conversation_ids = $${i++}`); vals.push(parse.data.conversationIds); }
  if (sets.length === 1) { res.status(400).json({ error: 'Nothing to update' }); return; }

  try {
    const result = await query<{ id: string }>(
      `UPDATE chat_folders SET ${sets.join(', ')} WHERE user_id = $1 AND id = $2 RETURNING id`,
      vals,
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/chat-folders/:id — delete a folder
router.delete('/:id', async (req, res) => {
  try {
    const result = await query<{ id: string }>(
      `DELETE FROM chat_folders WHERE id = $1 AND user_id = $2 RETURNING id`,
      [req.params.id, req.user!.sub],
    );
    if (!result.length) { res.status(404).json({ error: 'Not found' }); return; }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/chat-folders/conversations — list conversations, optionally filtered by folder
router.get('/conversations', async (req, res) => {
  const parse = z.object({
    folderId: z.string().uuid().optional(),
    limit: z.coerce.number().min(1).max(200).default(100),
  }).safeParse(req.query);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const userId = req.user!.sub;
  const { folderId, limit } = parse.data;

  try {
    let filterClause = '';
    const params: unknown[] = [userId, limit];

    if (folderId) {
      const folder = await query<{ filter_type: string; conversation_ids: string[] }>(
        `SELECT filter_type, conversation_ids FROM chat_folders WHERE id = $3 AND user_id = $1`,
        [userId, limit, folderId],
      );
      if (!folder.length) { res.status(404).json({ error: 'Folder not found' }); return; }

      const { filter_type, conversation_ids } = folder[0];
      if (filter_type === 'UNREAD') {
        filterClause = `AND (
          SELECT COUNT(*) FROM messages m2
          WHERE ((m2.sender_id = peer_id AND m2.recipient_id = $1) OR (m2.group_id = group_id))
            AND m2.read_at IS NULL AND m2.deleted_at IS NULL
        ) > 0`;
      } else if (filter_type === 'GROUPS') {
        filterClause = `AND group_id IS NOT NULL`;
      } else if (filter_type === 'CUSTOM' && conversation_ids.length > 0) {
        params.push(conversation_ids);
        filterClause = `AND (peer_id = ANY($${params.length}::uuid[]) OR group_id = ANY($${params.length}::uuid[]))`;
      }
    }

    // Summarize recent conversations from messages
    const convos = await query<{
      peer_id: string | null; group_id: string | null;
      last_ts: Date; unread_count: number;
    }>(
      `SELECT
         CASE WHEN sender_id = $1 THEN recipient_id ELSE sender_id END AS peer_id,
         NULL::uuid AS group_id,
         MAX(server_timestamp) AS last_ts,
         COUNT(*) FILTER (WHERE recipient_id = $1 AND read_at IS NULL AND deleted_at IS NULL)::int AS unread_count
       FROM messages
       WHERE (sender_id = $1 OR recipient_id = $1) AND group_id IS NULL AND deleted_at IS NULL
       GROUP BY peer_id
       ${filterClause}
       UNION ALL
       SELECT NULL AS peer_id, group_id, MAX(server_timestamp) AS last_ts, 0 AS unread_count
       FROM messages
       WHERE group_id IS NOT NULL AND deleted_at IS NULL
         AND EXISTS (SELECT 1 FROM group_members gm WHERE gm.group_id = messages.group_id AND gm.user_id = $1 AND gm.removed_at IS NULL)
       GROUP BY group_id
       ORDER BY last_ts DESC
       LIMIT $2`,
      params,
    );
    res.json({ conversations: convos });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
