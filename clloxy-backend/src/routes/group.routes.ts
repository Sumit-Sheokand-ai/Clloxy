import { Router } from 'express';
import { z } from 'zod';
import { authenticate } from '../middleware/authenticate';
import { query, execute, transaction } from '../db/connection';
import { sendToUser } from '../websocket/server';
import crypto from 'crypto';

const router = Router();

router.use(authenticate);

// Create group
router.post('/', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100),
    memberUserIds: z.array(z.string().uuid()).min(1).max(256),
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    const groupId = crypto.randomUUID();

    await transaction(async (client) => {
      await client.query(
        `INSERT INTO groups_tbl (id, name, created_by) VALUES ($1, $2, $3)`,
        [groupId, parse.data.name, req.user!.sub],
      );

      await client.query(
        `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'ADMIN')`,
        [groupId, req.user!.sub],
      );

      const otherMembers = parse.data.memberUserIds.filter((id) => id !== req.user!.sub);
      for (const userId of otherMembers) {
        await client.query(
          `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER')`,
          [groupId, userId],
        );
      }
    });

    res.status(201).json({ groupId });
  } catch (err) {
    console.error('Create group error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Add member
router.post('/:id/members', async (req, res) => {
  const schema = z.object({ userId: z.string().uuid() });
  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    await execute(
      `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER')`,
      [req.params.id, parse.data.userId],
    );
    res.status(201).json({ message: 'Member added. Clients must re-distribute sender keys.' });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Remove member
router.delete('/:id/members/:userId', async (req, res) => {
  try {
    await execute(
      `UPDATE group_members SET removed_at = NOW() WHERE group_id = $1 AND user_id = $2`,
      [req.params.id, req.params.userId],
    );

    await execute(
      `DELETE FROM sender_keys WHERE group_id = $1`,
      [req.params.id],
    );

    res.status(200).json({
      message: 'Member removed. All clients must rotate and re-distribute sender keys.',
    });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Upload sender key distribution for a group
router.post('/:id/sender-key', async (req, res) => {
  const schema = z.object({
    distributionId: z.string().uuid(),
    distributionMessage: z.string().min(1), // base64
  });

  const parse = schema.safeParse(req.body);
  if (!parse.success) {
    res.status(400).json({ error: 'Validation failed' });
    return;
  }

  try {
    const distMsgBuf = Buffer.from(parse.data.distributionMessage, 'base64');

    await execute(
      `INSERT INTO sender_keys (group_id, device_id, distribution_id, distribution_message)
       VALUES ($1, $2, $3, $4)
       ON CONFLICT (group_id, device_id) DO UPDATE
         SET distribution_id      = EXCLUDED.distribution_id,
             distribution_message = EXCLUDED.distribution_message`,
      [req.params.id, req.user!.deviceId, parse.data.distributionId, distMsgBuf],
    );

    res.status(204).send();
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Leave group
router.post('/:id/leave', async (req, res) => {
  const groupId = req.params.id;
  const userId = req.user!.sub;

  try {
    // Prevent last admin from leaving if other members exist
    const adminRows = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members
       WHERE group_id = $1 AND role = 'ADMIN' AND removed_at IS NULL`,
      [groupId],
    );
    const isLastAdmin = adminRows.length === 1 && adminRows[0].user_id === userId;
    if (isLastAdmin) {
      const others = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members
         WHERE group_id = $1 AND user_id != $2 AND removed_at IS NULL LIMIT 1`,
        [groupId, userId],
      );
      if (others.length) {
        res.status(400).json({ error: 'Promote another member to ADMIN before leaving' });
        return;
      }
    }

    await execute(
      `UPDATE group_members SET removed_at = NOW() WHERE group_id = $1 AND user_id = $2`,
      [groupId, userId],
    );
    await execute(
      `DELETE FROM sender_keys WHERE group_id = $1 AND device_id IN
       (SELECT id FROM devices WHERE user_id = $2)`,
      [groupId, userId],
    );

    // Notify remaining members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
      [groupId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:member_left', { groupId, userId });
    }

    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Change member role (caller must be ADMIN)
router.put('/:id/members/:userId/role', async (req, res) => {
  const schema = z.object({ role: z.enum(['ADMIN', 'MEMBER']) });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members
       WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Only admins can change member roles' });
      return;
    }

    await execute(
      `UPDATE group_members SET role = $1 WHERE group_id = $2 AND user_id = $3`,
      [parse.data.role, req.params.id, req.params.userId],
    );
    res.json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get sender keys for a group
router.get('/:id/sender-keys', async (req, res) => {
  try {
    const keys = await query<{
      device_id: string;
      distribution_id: string;
      distribution_message: Buffer;
    }>(
      `SELECT device_id, distribution_id, distribution_message FROM sender_keys WHERE group_id = $1`,
      [req.params.id],
    );

    res.json({
      distributions: keys.map((k) => ({
        deviceId: k.device_id,
        distributionId: k.distribution_id,
        distributionMessage: k.distribution_message.toString('base64'),
      })),
    });
  } catch (err) {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Update group info (admin only)
router.put('/:id', async (req, res) => {
  const schema = z.object({
    name: z.string().min(1).max(100).optional(),
    description: z.string().max(500).optional(),
    avatarUrl: z.string().url().optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }

    const updates: string[] = [];
    const values: (string | undefined)[] = [];
    let i = 1;
    if (parse.data.name) { updates.push(`name = $${i++}`); values.push(parse.data.name); }
    if (parse.data.description !== undefined) { updates.push(`description = $${i++}`); values.push(parse.data.description); }
    if (parse.data.avatarUrl) { updates.push(`avatar_url = $${i++}`); values.push(parse.data.avatarUrl); }
    if (!updates.length) { res.status(400).json({ error: 'Nothing to update' }); return; }

    values.push(req.params.id);
    await execute(`UPDATE groups_tbl SET ${updates.join(', ')} WHERE id = $${i}`, values);
    res.json({ ok: true });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Generate invite link
router.post('/:id/invite-link', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }

    const token = crypto.randomBytes(16).toString('hex');
    await execute(
      `UPDATE groups_tbl SET invite_token = $1 WHERE id = $2`,
      [token, req.params.id],
    );
    res.json({ inviteToken: token });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Revoke invite link
router.delete('/:id/invite-link', async (req, res) => {
  try {
    await execute(
      `UPDATE groups_tbl SET invite_token = NULL WHERE id = $1 AND EXISTS (
        SELECT 1 FROM group_members WHERE group_id = $1 AND user_id = $2 AND role = 'ADMIN' AND removed_at IS NULL
      )`,
      [req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Preview group by invite token
router.get('/join/:token', async (req, res) => {
  try {
    const groups = await query<{ id: string; name: string; member_count: number }>(
      `SELECT g.id, g.name,
              (SELECT COUNT(*) FROM group_members WHERE group_id = g.id AND removed_at IS NULL)::int AS member_count
       FROM groups_tbl g WHERE g.invite_token = $1`,
      [req.params.token],
    );
    if (!groups.length) { res.status(404).json({ error: 'Invalid invite link' }); return; }
    res.json(groups[0]);
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Join group by invite token — Phase G3: handles requires_approval
router.post('/join/:token', async (req, res) => {
  try {
    const groups = await query<{ id: string; requires_approval: boolean }>(
      `SELECT id, requires_approval FROM groups_tbl WHERE invite_token = $1`,
      [req.params.token],
    );
    if (!groups.length) { res.status(404).json({ error: 'Invalid invite link' }); return; }

    const { id: groupId, requires_approval } = groups[0];

    if (requires_approval) {
      await execute(
        `INSERT INTO group_join_requests (group_id, user_id) VALUES ($1, $2)
         ON CONFLICT (group_id, user_id) DO UPDATE SET status = 'PENDING', requested_at = NOW()`,
        [groupId, req.user!.sub],
      );
      // Notify admins
      const admins = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members WHERE group_id = $1 AND role = 'ADMIN' AND removed_at IS NULL`,
        [groupId],
      );
      for (const a of admins) {
        sendToUser(a.user_id, 'group:join_request', { groupId, userId: req.user!.sub });
      }
      res.json({ groupId, pending: true });
    } else {
      await execute(
        `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER')
         ON CONFLICT DO NOTHING`,
        [groupId, req.user!.sub],
      );
      res.json({ groupId, pending: false });
    }
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get group info
router.get('/:id', async (req, res) => {
  try {
    const groups = await query<{
      id: string; name: string; description: string | null;
      avatar_url: string | null; created_by: string; created_at: Date;
      requires_approval: boolean; send_messages_restriction: string; edit_info_restriction: string;
    }>(
      `SELECT id, name, description, avatar_url, created_by, created_at,
              requires_approval, send_messages_restriction, edit_info_restriction
       FROM groups_tbl WHERE id = $1`,
      [req.params.id],
    );
    if (!groups.length) { res.status(404).json({ error: 'Not found' }); return; }

    const members = await query<{
      user_id: string; display_name: string; avatar_url: string | null; role: string; joined_at: Date;
    }>(
      `SELECT gm.user_id, u.display_name, u.avatar_url, gm.role, gm.joined_at
       FROM group_members gm JOIN users u ON u.id = gm.user_id
       WHERE gm.group_id = $1 AND gm.removed_at IS NULL ORDER BY gm.joined_at ASC`,
      [req.params.id],
    );

    res.json({ ...groups[0], members });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Create a poll in a group
router.post('/:id/polls', async (req, res) => {
  const schema = z.object({
    question: z.string().min(1).max(500),
    options: z.array(z.object({ id: z.string(), text: z.string().min(1) })).min(2).max(12),
    allowMultiple: z.boolean().default(false),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    const pollId = crypto.randomUUID();
    await execute(
      `INSERT INTO polls (id, group_id, creator_id, question, options, allow_multiple)
       VALUES ($1, $2, $3, $4, $5, $6)`,
      [pollId, req.params.id, req.user!.sub, parse.data.question, JSON.stringify(parse.data.options), parse.data.allowMultiple],
    );
    res.status(201).json({ pollId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Vote on a poll
router.post('/polls/:pollId/vote', async (req, res) => {
  const schema = z.object({ optionIds: z.array(z.string()).min(1) });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `INSERT INTO poll_votes (poll_id, user_id, option_ids) VALUES ($1, $2, $3)
       ON CONFLICT (poll_id, user_id) DO UPDATE SET option_ids = EXCLUDED.option_ids, voted_at = NOW()`,
      [req.params.pollId, req.user!.sub, JSON.stringify(parse.data.optionIds)],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// Get poll results
router.get('/polls/:pollId/results', async (req, res) => {
  try {
    const polls = await query<{ id: string; question: string; options: string; allow_multiple: boolean }>(
      `SELECT id, question, options, allow_multiple FROM polls WHERE id = $1`,
      [req.params.pollId],
    );
    if (!polls.length) { res.status(404).json({ error: 'Poll not found' }); return; }

    const votes = await query<{ user_id: string; option_ids: string }>(
      `SELECT user_id, option_ids FROM poll_votes WHERE poll_id = $1`,
      [req.params.pollId],
    );

    const options = JSON.parse(polls[0].options);
    const voteCounts: Record<string, number> = {};
    for (const opt of options) voteCounts[opt.id] = 0;
    for (const v of votes) {
      const ids = JSON.parse(v.option_ids);
      for (const id of ids) {
        if (voteCounts[id] !== undefined) voteCounts[id]++;
      }
    }

    const myVote = votes.find((v) => v.user_id === req.user!.sub);
    const myOptionIds = myVote ? JSON.parse(myVote.option_ids) : [];

    res.json({
      pollId: polls[0].id,
      question: polls[0].question,
      allowMultiple: polls[0].allow_multiple,
      totalVotes: votes.length,
      options: options.map((o: { id: string; text: string }) => ({
        ...o,
        voteCount: voteCounts[o.id] ?? 0,
        isVotedByMe: myOptionIds.includes(o.id),
      })),
    });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PUT /api/groups/:id/permissions — admin only, update send/edit restrictions + join approval (Phase 4 + G3)
router.put('/:id/permissions', async (req, res) => {
  const schema = z.object({
    sendMessagesRestriction: z.enum(['ALL', 'ADMINS_ONLY']).optional(),
    editInfoRestriction: z.enum(['ALL', 'ADMINS_ONLY']).optional(),
    requiresApproval: z.boolean().optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }

    const updates: string[] = [];
    const values: unknown[] = [];
    let idx = 1;

    if (parse.data.sendMessagesRestriction !== undefined) {
      updates.push(`send_messages_restriction = $${idx++}`);
      values.push(parse.data.sendMessagesRestriction);
    }
    if (parse.data.editInfoRestriction !== undefined) {
      updates.push(`edit_info_restriction = $${idx++}`);
      values.push(parse.data.editInfoRestriction);
    }
    if (parse.data.requiresApproval !== undefined) {
      updates.push(`requires_approval = $${idx++}`);
      values.push(parse.data.requiresApproval);
    }
    if (updates.length === 0) { res.status(400).json({ error: 'Nothing to update' }); return; }

    values.push(req.params.id);
    await execute(
      `UPDATE groups_tbl SET ${updates.join(', ')} WHERE id = $${idx}`,
      values,
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/groups/:id/pinned — Phase G2
router.get('/:id/pinned', async (req, res) => {
  try {
    const rows = await query<{ pinned_message_id: string | null }>(
      `SELECT pinned_message_id FROM groups_tbl WHERE id = $1`,
      [req.params.id],
    );
    if (!rows.length) { res.status(404).json({ error: 'Group not found' }); return; }
    res.json({ messageId: rows[0].pinned_message_id ?? null });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/pin/:messageId — admin only, Phase G2
router.post('/:id/pin/:messageId', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE groups_tbl SET pinned_message_id = $1 WHERE id = $2`,
      [req.params.messageId, req.params.id],
    );
    // Notify all group members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
      [req.params.id],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:pinned', { groupId: req.params.id, messageId: req.params.messageId });
    }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/groups/:id/pin — admin only, Phase G2
router.delete('/:id/pin', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE groups_tbl SET pinned_message_id = NULL WHERE id = $1`,
      [req.params.id],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/join-requests/:userId/approve — admin only, Phase G3
router.post('/:id/join-requests/:userId/approve', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE group_join_requests SET status = 'APPROVED' WHERE group_id = $1 AND user_id = $2 AND status = 'PENDING'`,
      [req.params.id, req.params.userId],
    );
    await execute(
      `INSERT INTO group_members (group_id, user_id, role) VALUES ($1, $2, 'MEMBER') ON CONFLICT DO NOTHING`,
      [req.params.id, req.params.userId],
    );
    sendToUser(req.params.userId, 'group:join_approved', { groupId: req.params.id });
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/groups/:id/join-requests/:userId — admin only (reject), Phase G3
router.delete('/:id/join-requests/:userId', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE group_join_requests SET status = 'REJECTED' WHERE group_id = $1 AND user_id = $2 AND status = 'PENDING'`,
      [req.params.id, req.params.userId],
    );
    sendToUser(req.params.userId, 'group:join_rejected', { groupId: req.params.id });
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/groups/:id/join-requests — admin only, Phase G3
router.get('/:id/join-requests', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    const requests = await query<{ user_id: string; requested_at: string }>(
      `SELECT gjr.user_id, gjr.requested_at, u.phone_hash
       FROM group_join_requests gjr
       JOIN users u ON u.id = gjr.user_id
       WHERE gjr.group_id = $1 AND gjr.status = 'PENDING'
       ORDER BY gjr.requested_at ASC`,
      [req.params.id],
    );
    res.json({ requests });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Group Events
// ============================================================

// POST /api/groups/:id/events — create a group event
router.post('/:id/events', async (req, res) => {
  const schema = z.object({
    title:       z.string().min(1).max(200),
    description: z.string().max(1000).optional(),
    eventAt:     z.string().datetime(),
    location:    z.string().max(300).optional(),
  });
  const parse = schema.safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    const eventId = crypto.randomUUID();
    await execute(
      `INSERT INTO group_events (id, group_id, created_by_id, title, description, event_at, location)
       VALUES ($1, $2, $3, $4, $5, $6, $7)`,
      [eventId, req.params.id, req.user!.sub, parse.data.title, parse.data.description ?? null,
       new Date(parse.data.eventAt), parse.data.location ?? null],
    );

    // Notify members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
      [req.params.id],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:event:created', { groupId: req.params.id, eventId, title: parse.data.title });
    }
    res.status(201).json({ eventId });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// GET /api/groups/:id/events — list upcoming events
router.get('/:id/events', async (req, res) => {
  try {
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    const events = await query<{
      id: string; title: string; description: string | null; event_at: Date;
      location: string | null; is_pinned: boolean; created_by_id: string; going_count: number;
    }>(
      `SELECT ge.id, ge.title, ge.description, ge.event_at, ge.location, ge.is_pinned, ge.created_by_id,
              (SELECT COUNT(*) FROM group_event_rsvps ger WHERE ger.event_id = ge.id AND ger.response = 'GOING')::int AS going_count
       FROM group_events ge
       WHERE ge.group_id = $1
       ORDER BY ge.is_pinned DESC, ge.event_at ASC
       LIMIT 100`,
      [req.params.id],
    );
    res.json({ events });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/events/:eventId/rsvp — RSVP to an event
router.post('/:id/events/:eventId/rsvp', async (req, res) => {
  const parse = z.object({ response: z.enum(['GOING', 'NOT_GOING', 'MAYBE']) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    await execute(
      `INSERT INTO group_event_rsvps (event_id, user_id, response)
       VALUES ($1, $2, $3)
       ON CONFLICT (event_id, user_id) DO UPDATE SET response = EXCLUDED.response, rsvped_at = NOW()`,
      [req.params.eventId, req.user!.sub, parse.data.response],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/events/:eventId/pin — admin only, pin event
router.post('/:id/events/:eventId/pin', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(`UPDATE group_events SET is_pinned = TRUE WHERE id = $1 AND group_id = $2`, [req.params.eventId, req.params.id]);
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Group Member Custom Tags
// ============================================================

// PUT /api/groups/:id/members/:userId/tag — set a tag for a member
router.put('/:id/members/:userId/tag', async (req, res) => {
  const parse = z.object({ tag: z.string().min(1).max(60) }).safeParse(req.body);
  if (!parse.success) { res.status(400).json({ error: 'Validation failed' }); return; }

  try {
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    await execute(
      `INSERT INTO group_member_tags (group_id, member_id, owner_id, tag)
       VALUES ($1, $2, $3, $4)
       ON CONFLICT (group_id, member_id, owner_id) DO UPDATE SET tag = EXCLUDED.tag`,
      [req.params.id, req.params.userId, req.user!.sub, parse.data.tag],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/groups/:id/members/:userId/tag — remove tag
router.delete('/:id/members/:userId/tag', async (req, res) => {
  try {
    await execute(
      `DELETE FROM group_member_tags WHERE group_id = $1 AND member_id = $2 AND owner_id = $3`,
      [req.params.id, req.params.userId, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Silent Group Exit
// ============================================================

// Extend the existing leave route is already handled;
// add a dedicated silent endpoint for clarity
router.post('/:id/leave-silent', async (req, res) => {
  const groupId = req.params.id;
  const userId = req.user!.sub;

  try {
    const adminRows = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND role = 'ADMIN' AND removed_at IS NULL`,
      [groupId],
    );
    const isLastAdmin = adminRows.length === 1 && adminRows[0].user_id === userId;
    if (isLastAdmin) {
      const others = await query<{ user_id: string }>(
        `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id != $2 AND removed_at IS NULL LIMIT 1`,
        [groupId, userId],
      );
      if (others.length) {
        res.status(400).json({ error: 'Promote another member to ADMIN before leaving' }); return;
      }
    }

    await execute(
      `UPDATE group_members SET removed_at = NOW() WHERE group_id = $1 AND user_id = $2`,
      [groupId, userId],
    );
    await execute(
      `DELETE FROM sender_keys WHERE group_id = $1 AND device_id IN (SELECT id FROM devices WHERE user_id = $2)`,
      [groupId, userId],
    );

    // Notify only admins (silent exit — no notification to regular members)
    const admins = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND role = 'ADMIN' AND removed_at IS NULL`,
      [groupId],
    );
    for (const a of admins) {
      sendToUser(a.user_id, 'group:member_left_silent', { groupId, userId });
    }

    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Group Message Queue (Admin Review mode)
// ============================================================

// GET /api/groups/:id/message-queue — admin only, list pending messages
router.get('/:id/message-queue', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    const items = await query<{
      id: string; sender_id: string; content_type: string; queued_at: Date;
    }>(
      `SELECT id, sender_id, content_type, queued_at FROM group_message_queue
       WHERE group_id = $1 AND reviewed_at IS NULL
       ORDER BY queued_at ASC`,
      [req.params.id],
    );
    res.json({ queue: items });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/message-queue/:queueId/approve — approve a queued message
router.post('/:id/message-queue/:queueId/approve', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }

    const rows = await query<{
      sender_id: string; ciphertext: Buffer; content_type: string;
    }>(
      `UPDATE group_message_queue SET approved = TRUE, reviewed_at = NOW(), reviewer_id = $3
       WHERE id = $1 AND group_id = $2 AND reviewed_at IS NULL
       RETURNING sender_id, ciphertext, content_type`,
      [req.params.queueId, req.params.id, req.user!.sub],
    );
    if (!rows.length) { res.status(404).json({ error: 'Not found or already reviewed' }); return; }

    // Fan out the approved message to all members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
      [req.params.id],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:message:approved', {
        groupId: req.params.id,
        senderId: rows[0].sender_id,
        ciphertext: rows[0].ciphertext.toString('base64'),
        contentType: rows[0].content_type,
      });
    }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// DELETE /api/groups/:id/message-queue/:queueId — reject a queued message
router.delete('/:id/message-queue/:queueId', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE group_message_queue SET approved = FALSE, reviewed_at = NOW(), reviewer_id = $3
       WHERE id = $1 AND group_id = $2 AND reviewed_at IS NULL`,
      [req.params.queueId, req.params.id, req.user!.sub],
    );
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/members/:userId/history-bundle
// Admin sends recent encrypted messages to a newly joined member
router.post('/:id/members/:userId/history-bundle', authenticate, async (req, res) => {
  try {
    const { id: groupId, userId: newMemberId } = req.params;
    const count = Math.min(parseInt(req.query.count as string) || 25, 100);

    // Admin/moderator check
    const membership = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [groupId, req.user!.sub],
    );
    if (!membership.length || !['ADMIN', 'MODERATOR'].includes(membership[0].role)) {
      res.status(403).json({ error: 'Not an admin' }); return;
    }

    // Fetch last N messages (still encrypted — sender re-encrypts for new member)
    const messages = await query<{
      id: string; ciphertext: Buffer; sender_id: string; created_at: Date;
    }>(
      `SELECT id, ciphertext, sender_id, created_at FROM messages
       WHERE group_id = $1 AND deleted_at IS NULL
       ORDER BY created_at DESC LIMIT $2`,
      [groupId, count],
    );

    res.json({
      messages: messages.reverse().map((m) => ({
        id: m.id,
        ciphertext: m.ciphertext.toString('base64'),
        senderId: m.sender_id,
        createdAt: m.created_at,
      })),
    });
  } catch (err) {
    console.error('history-bundle error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

// ============================================================
// Group Voice Chat (drop-in)
// ============================================================

// POST /api/groups/:id/voice-chat/start — start or join voice chat
router.post('/:id/voice-chat/start', async (req, res) => {
  const groupId = req.params.id;
  const userId  = req.user!.sub;

  try {
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [groupId, userId],
    );
    if (!membership.length) { res.status(403).json({ error: 'Not a member' }); return; }

    const roomId = `voice-chat-${groupId}`;
    // Record the voice chat room
    await execute(
      `UPDATE groups_tbl SET voice_chat_room_id = $1, voice_chat_active_at = NOW() WHERE id = $2`,
      [roomId, groupId],
    );

    // Generate LiveKit token
    const { AccessToken } = await import('livekit-server-sdk');
    const { env } = await import('../config/env');
    const token = new AccessToken(env.LIVEKIT_API_KEY, env.LIVEKIT_API_SECRET, { identity: userId });
    token.addGrant({ roomJoin: true, room: roomId, canPublish: true, canSubscribe: true });

    // Notify other members
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id != $2 AND removed_at IS NULL`,
      [groupId, userId],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:voice_chat:active', { groupId, roomId, startedBy: userId });
    }

    res.json({ roomId, token: await token.toJwt() });
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// POST /api/groups/:id/voice-chat/end — end voice chat (admin or owner only)
router.post('/:id/voice-chat/end', async (req, res) => {
  try {
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || callerRole[0].role !== 'ADMIN') {
      res.status(403).json({ error: 'Admins only' }); return;
    }
    await execute(
      `UPDATE groups_tbl SET voice_chat_room_id = NULL, voice_chat_active_at = NULL WHERE id = $1`,
      [req.params.id],
    );
    const members = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL`,
      [req.params.id],
    );
    for (const m of members) {
      sendToUser(m.user_id, 'group:voice_chat:ended', { groupId: req.params.id });
    }
    res.status(204).send();
  } catch {
    res.status(500).json({ error: 'Internal server error' });
  }
});

// PATCH /api/groups/:id/members/:userId/tag
router.patch('/:id/members/:userId/tag', async (req, res) => {
  try {
    const { tag } = req.body;
    if (!tag || typeof tag !== 'string' || tag.length > 50)
      return res.status(400).json({ error: 'Invalid tag' });

    // Check if requester is admin or moderator
    const callerRole = await query<{ role: string }>(
      `SELECT role FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.user!.sub],
    );
    if (!callerRole.length || !['ADMIN', 'MODERATOR'].includes(callerRole[0].role)) {
      res.status(403).json({ error: 'Not an admin' }); return;
    }

    // Ensure target is a member
    const membership = await query<{ user_id: string }>(
      `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2 AND removed_at IS NULL`,
      [req.params.id, req.params.userId],
    );
    if (!membership.length) { res.status(404).json({ error: 'Member not found' }); return; }

    // Upsert into group_member_tags (GroupMemberTag model: groupId + memberId + ownerId = PK)
    await execute(
      `INSERT INTO group_member_tags (group_id, member_id, owner_id, tag)
       VALUES ($1, $2, $3, $4)
       ON CONFLICT (group_id, member_id, owner_id) DO UPDATE SET tag = EXCLUDED.tag`,
      [req.params.id, req.params.userId, req.user!.sub, tag],
    );

    res.json({ ok: true });
  } catch (err) {
    console.error('member tag error:', err);
    res.status(500).json({ error: 'Internal server error' });
  }
});

export default router;

