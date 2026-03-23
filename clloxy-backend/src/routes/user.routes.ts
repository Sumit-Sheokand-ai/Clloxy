import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, transaction } from '../db/connection';
import { getRedis } from '../config/redis';
import { tokenRevocationService } from '../services/token-revocation.service';

const router = Router();

// --- Profile ---

router.get('/me', authenticate, async (req, res) => {
  try {
    const rows = await query<{ display_name: string; avatar_url: string | null; phone: string }>(
      `SELECT display_name, avatar_url, phone FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'User not found' }); return; }
    const row = rows[0];
    res.json({ displayName: row.display_name, avatarUrl: row.avatar_url ?? null, phone: row.phone });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

router.put('/me', authenticate, async (req, res) => {
  const parse = z.object({
    displayName: z.string().min(1).max(50).optional(),
    avatarUrl: z.string().max(512).optional(),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const { displayName, avatarUrl } = parse.data;
  if (!displayName && !avatarUrl) { res.status(400).json({ error: 'Nothing to update' }); return; }

  try {
    if (displayName && avatarUrl) {
      await execute(
        `UPDATE users SET display_name = $1, avatar_url = $2 WHERE id = $3`,
        [displayName, avatarUrl, req.user!.sub],
      );
    } else if (displayName) {
      await execute(
        `UPDATE users SET display_name = $1 WHERE id = $2`,
        [displayName, req.user!.sub],
      );
    } else {
      await execute(
        `UPDATE users SET avatar_url = $1 WHERE id = $2`,
        [avatarUrl, req.user!.sub],
      );
    }
    res.status(200).json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Account Deletion ---

router.delete('/me', authenticate, async (req, res) => {
  const userId = req.user!.sub;
  try {
    await transaction(async (client) => {
      await client.query(
        `UPDATE users SET deletion_requested_at = NOW() WHERE id = $1`,
        [userId],
      );
      await client.query(
        `UPDATE refresh_tokens SET revoked_at = NOW() WHERE user_id = $1 AND revoked_at IS NULL`,
        [userId],
      );
      await client.query(
        `DELETE FROM devices WHERE user_id = $1`,
        [userId],
      );
      await client.query(
        `UPDATE messages SET deleted_at = NOW(), deleted_by = $1
         WHERE sender_id = $1 AND deleted_at IS NULL`,
        [userId],
      );
    });
    // Immediately revoke all live access tokens
    await tokenRevocationService.setRevokeAllBefore(userId, Date.now());
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Presence ---

router.get('/:id/presence', authenticate, async (req, res) => {
  const redis = getRedis();
  const targetId = req.params.id;
  const requesterId = req.user!.sub;

  try {
    // Phase 10: enforce last_seen_visibility server-side
    const userRows = await query<{ last_seen_at: Date | null; last_seen_visibility: string }>(
      `SELECT last_seen_at, COALESCE(last_seen_visibility, 'EVERYONE') AS last_seen_visibility FROM users WHERE id = $1`,
      [targetId],
    );
    if (!userRows.length) { res.status(404).json({ error: 'Not found' }); return; }

    const { last_seen_visibility } = userRows[0];

    if (requesterId !== targetId && last_seen_visibility === 'NOBODY') {
      res.json({ userId: targetId, online: false, lastSeenAt: null });
      return;
    }

    if (requesterId !== targetId && last_seen_visibility === 'CONTACTS') {
      const inContacts = await query<{ owner_id: string }>(
        `SELECT owner_id FROM contacts WHERE owner_id = $1 AND contact_user_id = $2`,
        [requesterId, targetId],
      );
      if (!inContacts.length) {
        res.json({ userId: targetId, online: false, lastSeenAt: null });
        return;
      }
    }

    const online = redis ? (await redis.exists(`presence:${targetId}`)) === 1 : false;
    if (online) {
      res.json({ userId: targetId, online: true, lastSeenAt: null });
      return;
    }
    res.json({ userId: targetId, online: false, lastSeenAt: userRows[0].last_seen_at ?? null });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Blocking ---

// List blocked users
router.get('/blocks', authenticate, async (req, res) => {
  try {
    const blocks = await query<{ blocked_id: string }>(
      `SELECT blocked_id FROM user_blocks WHERE blocker_id = $1`,
      [req.user!.sub],
    );
    res.json({ blockedIds: blocks.map((b) => b.blocked_id) });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Block a user
router.post('/:id/block', authenticate, async (req, res) => {
  try {
    await execute(
      `INSERT INTO user_blocks (blocker_id, blocked_id) VALUES ($1, $2)
       ON CONFLICT (blocker_id, blocked_id) DO NOTHING`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Unblock a user
router.delete('/:id/block', authenticate, async (req, res) => {
  try {
    await execute(
      `DELETE FROM user_blocks WHERE blocker_id = $1 AND blocked_id = $2`,
      [req.user!.sub, req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// --- Contact Discovery (privacy-preserving — uses SHA-256 phone hashes) ---

router.post('/discover', authenticate, async (req, res) => {
  const parse = z.object({
    phoneHashes: z.array(z.string().length(64)).min(1).max(500),
  }).safeParse(req.body);

  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const matches = await query<{ phone_hash: string; id: string; display_name: string }>(
      `SELECT phone_hash, id, display_name
       FROM users
       WHERE phone_hash = ANY($1) AND deleted_at IS NULL AND phone_hash IS NOT NULL`,
      [parse.data.phoneHashes],
    );

    // Never return raw phone numbers
    res.json({
      matches: matches.map((m) => ({
        phoneHash: m.phone_hash,
        userId: m.id,
        displayName: m.display_name,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/users/contacts/sync — discover + persist contacts in one step
router.post('/contacts/sync', authenticate, async (req, res) => {
  const parse = z.object({
    phoneHashes: z.array(z.string().length(64)).min(1).max(500),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const requesterId = req.user!.sub;
  try {
    const matches = await query<{ phone_hash: string; id: string; display_name: string }>(
      `SELECT phone_hash, id, display_name
       FROM users
       WHERE phone_hash = ANY($1) AND deleted_at IS NULL AND phone_hash IS NOT NULL AND id != $2`,
      [parse.data.phoneHashes, requesterId],
    );

    // Persist found contacts (upsert — ignore duplicates)
    for (const match of matches) {
      await execute(
        `INSERT INTO contacts (owner_id, contact_user_id)
         VALUES ($1, $2)
         ON CONFLICT (owner_id, contact_user_id) DO NOTHING`,
        [requesterId, match.id],
      );
    }

    res.json({
      contacts: matches.map((m) => ({
        phoneHash: m.phone_hash,
        userId: m.id,
        displayName: m.display_name,
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Enhanced profile endpoint — Phase 10: enforce profile_photo_visibility and about_visibility
router.get('/:id/profile', async (req, res) => {
  const requesterId = req.user?.sub;
  try {
    const users = await query<{
      id: string; display_name: string; avatar_url: string | null;
      about: string | null; phone_number: string;
      last_seen_at: Date | null; last_seen_visibility: string;
      profile_photo_visibility: string; about_visibility: string;
    }>(
      `SELECT id, display_name, avatar_url, about, phone_number, last_seen_at,
              COALESCE(last_seen_visibility, 'EVERYONE') AS last_seen_visibility,
              COALESCE(profile_photo_visibility, 'EVERYONE') AS profile_photo_visibility,
              COALESCE(about_visibility, 'EVERYONE') AS about_visibility
       FROM users WHERE id = $1`,
      [req.params.id],
    );
    if (!users.length) { res.status(404).json({ error: 'User not found' }); return; }
    const u = users[0];
    const isSelf = requesterId === req.params.id;

    // last seen
    let lastSeenAt: Date | null = null;
    if (isSelf || u.last_seen_visibility === 'EVERYONE') {
      lastSeenAt = u.last_seen_at;
    } else if (u.last_seen_visibility === 'CONTACTS' && requesterId) {
      const inContacts = await query<{ owner_id: string }>(
        `SELECT owner_id FROM contacts WHERE owner_id = $1 AND contact_user_id = $2`,
        [requesterId, req.params.id],
      );
      if (inContacts.length) lastSeenAt = u.last_seen_at;
    }

    // avatar
    let avatarUrl: string | null = u.avatar_url;
    if (!isSelf && u.profile_photo_visibility === 'NOBODY') avatarUrl = null;
    else if (!isSelf && u.profile_photo_visibility === 'CONTACTS' && requesterId) {
      const inContacts = await query<{ owner_id: string }>(
        `SELECT owner_id FROM contacts WHERE owner_id = $1 AND contact_user_id = $2`,
        [requesterId, req.params.id],
      );
      if (!inContacts.length) avatarUrl = null;
    }

    // about
    let about: string | null = u.about;
    if (!isSelf && u.about_visibility === 'NOBODY') about = null;
    else if (!isSelf && u.about_visibility === 'CONTACTS' && requesterId) {
      const inContacts = await query<{ owner_id: string }>(
        `SELECT owner_id FROM contacts WHERE owner_id = $1 AND contact_user_id = $2`,
        [requesterId, req.params.id],
      );
      if (!inContacts.length) about = null;
    }

    res.json({
      id: u.id,
      displayName: u.display_name,
      avatarUrl,
      about,
      phoneNumber: u.phone_number,
      lastSeenAt,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get privacy settings
router.get('/me/privacy', authenticate, async (req, res) => {
  try {
    const rows = await query<{
      last_seen_visibility: string;
      profile_photo_visibility: string;
      about_visibility: string;
      status_visibility: string;
      groups_who_can_add: string;
      read_receipts_enabled: boolean;
      silence_unknown_callers: boolean;
      global_disappear_timer_seconds: number;
    }>(
      `SELECT last_seen_visibility, profile_photo_visibility, about_visibility,
              status_visibility, groups_who_can_add, read_receipts_enabled,
              silence_unknown_callers, global_disappear_timer_seconds
       FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'User not found' }); return; }
    const r = rows[0];
    res.json({
      lastSeenVisibility: r.last_seen_visibility,
      profilePhotoVisibility: r.profile_photo_visibility,
      aboutVisibility: r.about_visibility,
      statusVisibility: r.status_visibility,
      groupsWhoCanAdd: r.groups_who_can_add,
      readReceiptsEnabled: r.read_receipts_enabled,
      silenceUnknownCallers: r.silence_unknown_callers,
      globalDisappearTimerSeconds: r.global_disappear_timer_seconds,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Update privacy settings — Phase 10: extended fields
router.put('/me/privacy', authenticate, async (req, res) => {
  const schema = z.object({
    lastSeenVisibility: z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    profilePhotoVisibility: z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    groupsWhoCanAdd: z.enum(['EVERYONE', 'CONTACTS', 'ADMINS']).optional(),
    statusVisibility: z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    aboutVisibility: z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    readReceiptsEnabled: z.boolean().optional(),
    silenceUnknownCallers: z.boolean().optional(),
    globalDisappearTimerSeconds: z.number().int().min(0).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const updates: string[] = [];
  const values: unknown[] = [];
  let i = 1;
  const d = parse.data;
  if (d.lastSeenVisibility !== undefined) { updates.push(`last_seen_visibility = $${i++}`); values.push(d.lastSeenVisibility); }
  if (d.profilePhotoVisibility !== undefined) { updates.push(`profile_photo_visibility = $${i++}`); values.push(d.profilePhotoVisibility); }
  if (d.groupsWhoCanAdd !== undefined) { updates.push(`groups_who_can_add = $${i++}`); values.push(d.groupsWhoCanAdd); }
  if (d.statusVisibility !== undefined) { updates.push(`status_visibility = $${i++}`); values.push(d.statusVisibility); }
  if (d.aboutVisibility !== undefined) { updates.push(`about_visibility = $${i++}`); values.push(d.aboutVisibility); }
  if (d.readReceiptsEnabled !== undefined) { updates.push(`read_receipts_enabled = $${i++}`); values.push(d.readReceiptsEnabled); }
  if (d.silenceUnknownCallers !== undefined) { updates.push(`silence_unknown_callers = $${i++}`); values.push(d.silenceUnknownCallers); }
  if (d.globalDisappearTimerSeconds !== undefined) { updates.push(`global_disappear_timer_seconds = $${i++}`); values.push(d.globalDisappearTimerSeconds); }

  if (!updates.length) { res.status(400).json({ error: 'Nothing to update' }); return; }

  try {
    values.push(req.user!.sub);
    await execute(`UPDATE users SET ${updates.join(', ')} WHERE id = $${i}`, values);
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Update about bio
router.put('/me/about', async (req, res) => {
  const parse = z.object({ about: z.string().max(139) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'About max 139 chars' }); return; }

  try {
    await execute(`UPDATE users SET about = $1 WHERE id = $2`, [parse.data.about, req.user!.sub]);
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Report a user
router.post('/:id/report', async (req, res) => {
  const parse = z.object({
    reason: z.enum(['spam', 'fake', 'inappropriate', 'harassment', 'other']),
  }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `INSERT INTO user_reports (reporter_id, reported_id, reason) VALUES ($1, $2, $3)`,
      [req.user!.sub, req.params.id, parse.data.reason],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Change phone — Phase K2
// Step 1: request OTP for new number
router.post('/me/change-phone/request', authenticate, async (req, res) => {
  const parse = z.object({ newPhone: z.string().min(7) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const redis = getRedis();
    if (!redis) {
      res.status(503).json({ error: 'Service temporarily unavailable' });
      return;
    }
    const otp = Math.floor(100000 + Math.random() * 900000).toString();
    await redis.set(`change_phone:${req.user!.sub}`, JSON.stringify({ phone: parse.data.newPhone, otp }), { ex: 600 });
    // In production: send OTP via SMS; here we log for development
    console.log(`[ChangePhone] OTP for ${parse.data.newPhone}: ${otp}`);
    res.json({ sent: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Step 2: confirm OTP and update phone
router.post('/me/change-phone/confirm', authenticate, async (req, res) => {
  const parse = z.object({ newPhone: z.string().min(7), otp: z.string().length(6) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const redis = getRedis();
    if (!redis) {
      res.status(503).json({ error: 'Service temporarily unavailable' });
      return;
    }
    const raw = await redis.get(`change_phone:${req.user!.sub}`);
    if (!raw) { res.status(400).json({ error: 'OTP expired or not found' }); return; }

    const { phone, otp } = JSON.parse(String(raw)) as { phone: string; otp: string };
    if (phone !== parse.data.newPhone || otp !== parse.data.otp) {
      res.status(400).json({ error: 'Invalid code' }); return;
    }

    await execute(`UPDATE users SET phone = $1 WHERE id = $2`, [parse.data.newPhone, req.user!.sub]);
    await redis.del(`change_phone:${req.user!.sub}`);
    res.json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Account data export — Phase K3
router.get('/me/export', authenticate, async (req, res) => {
  try {
    const rows = await query<{ display_name: string; phone: string; created_at: Date }>(
      `SELECT display_name, phone, created_at FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'User not found' }); return; }

    const groups = await query<{ name: string; joined_at: Date }>(
      `SELECT g.name, gm.joined_at FROM group_members gm
       JOIN groups_tbl g ON g.id = gm.group_id
       WHERE gm.user_id = $1 AND gm.removed_at IS NULL`,
      [req.user!.sub],
    );

    res.json({
      account: rows[0],
      groups,
      exportedAt: new Date().toISOString(),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Block unknown messages toggle
// ============================================================

router.put('/me/privacy/block-unknown-messages', authenticate, async (req, res) => {
  const parse = z.object({ blockUnknownMessages: z.boolean() }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `UPDATE users SET block_unknown_messages = $1 WHERE id = $2`,
      [parse.data.blockUnknownMessages, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Strict settings preset — batch-apply all restrictive privacy defaults
// ============================================================

router.post('/me/privacy/strict', authenticate, async (req, res) => {
  try {
    await execute(
      `UPDATE users SET
         last_seen_visibility         = 'NOBODY',
         profile_photo_visibility     = 'CONTACTS',
         about_visibility             = 'CONTACTS',
         status_visibility            = 'CONTACTS',
         groups_who_can_add           = 'CONTACTS',
         read_receipts_enabled        = FALSE,
         silence_unknown_callers      = TRUE,
         block_unknown_messages       = TRUE
       WHERE id = $1`,
      [req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Privacy settings summary (for Privacy Checkup)
// ============================================================

router.get('/me/privacy', authenticate, async (req, res) => {
  try {
    const rows = await query<{
      last_seen_visibility: string;
      profile_photo_visibility: string;
      about_visibility: string;
      status_visibility: string;
      groups_who_can_add: string;
      read_receipts_enabled: boolean;
      silence_unknown_callers: boolean;
      block_unknown_messages: boolean;
    }>(
      `SELECT last_seen_visibility, profile_photo_visibility, about_visibility, status_visibility,
              groups_who_can_add, read_receipts_enabled, silence_unknown_callers, block_unknown_messages
       FROM users WHERE id = $1`,
      [req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found' }); return; }
    const r = rows[0];
    res.json({
      lastSeenVisibility:      r.last_seen_visibility,
      profilePhotoVisibility:  r.profile_photo_visibility,
      aboutVisibility:         r.about_visibility,
      statusVisibility:        r.status_visibility,
      groupsWhoCanAdd:         r.groups_who_can_add,
      readReceiptsEnabled:     r.read_receipts_enabled,
      silenceUnknownCallers:   r.silence_unknown_callers,
      blockUnknownMessages:    r.block_unknown_messages,
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/users/me/privacy — update individual privacy fields
router.put('/me/privacy', authenticate, async (req, res) => {
  const schema = z.object({
    lastSeenVisibility:      z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    profilePhotoVisibility:  z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    aboutVisibility:         z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    statusVisibility:        z.enum(['CONTACTS', 'EVERYONE', 'NOBODY', 'CUSTOM']).optional(),
    groupsWhoCanAdd:         z.enum(['EVERYONE', 'CONTACTS', 'NOBODY']).optional(),
    readReceiptsEnabled:     z.boolean().optional(),
    silenceUnknownCallers:   z.boolean().optional(),
    blockUnknownMessages:    z.boolean().optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  const sets: string[] = [];
  const vals: unknown[] = [];
  let i = 1;

  const fieldMap: Record<string, string> = {
    lastSeenVisibility:     'last_seen_visibility',
    profilePhotoVisibility: 'profile_photo_visibility',
    aboutVisibility:        'about_visibility',
    statusVisibility:       'status_visibility',
    groupsWhoCanAdd:        'groups_who_can_add',
    readReceiptsEnabled:    'read_receipts_enabled',
    silenceUnknownCallers:  'silence_unknown_callers',
    blockUnknownMessages:   'block_unknown_messages',
  };

  for (const [key, col] of Object.entries(fieldMap)) {
    const val = (parse.data as Record<string, unknown>)[key];
    if (val !== undefined) { sets.push(`${col} = $${i++}`); vals.push(val); }
  }

  if (!sets.length) { res.status(400).json({ error: 'Nothing to update' }); return; }

  vals.push(req.user!.sub);
  try {
    await execute(`UPDATE users SET ${sets.join(', ')} WHERE id = $${i}`, vals);
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;
