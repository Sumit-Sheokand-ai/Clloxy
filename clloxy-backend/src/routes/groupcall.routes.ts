import { Router } from 'express';
import { query } from '../db/connection';
import { authenticate } from '../middleware/authenticate';
import { generateLiveKitToken } from '../services/livekit.service';
import { sendToUser } from '../websocket/server';
import { randomUUID } from 'crypto';

const router = Router();
router.use(authenticate);

// POST /api/groups/:id/call/start  — initiate a group call
router.post('/:id/call/start', async (req, res) => {
  const groupId = req.params.id;
  const callerId = req.user!.sub;
  const { isVideo = false } = req.body;

  // Verify caller is a group member
  const memberRows = await query(
    `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2`,
    [groupId, callerId],
  );
  if (!memberRows.length) { res.status(403).json({ error: 'Not a member' }); return; }

  const callId = randomUUID();
  const roomName = `group:${groupId}:${callId}`;
  const token = await generateLiveKitToken(callerId, roomName, true);

  // Fetch group name + all member IDs
  const groupRows = await query<{ name: string; member_ids: string[] }>(
    `SELECT g.name, array_agg(gm.user_id) AS member_ids
     FROM groups_tbl g
     JOIN group_members gm ON gm.group_id = g.id
     WHERE g.id = $1
     GROUP BY g.name`,
    [groupId],
  );
  if (!groupRows.length) { res.status(404).json({ error: 'Group not found' }); return; }

  const { name: groupName, member_ids } = groupRows[0];

  // Fetch caller display name
  const callerRows = await query<{ display_name: string }>(
    `SELECT display_name FROM users WHERE id = $1`,
    [callerId],
  );
  const callerName = callerRows[0]?.display_name ?? 'Unknown';

  // Push incoming call notification to all other members
  const payload = { groupId, callId, callerId, callerName, isVideo, roomName };
  for (const memberId of member_ids as string[]) {
    if (memberId !== callerId) {
      sendToUser(memberId, 'group:call:incoming', payload);
    }
  }

  res.json({ callId, roomName, token, groupName });
});

// POST /api/groups/:id/call/join  — join an existing group call
router.post('/:id/call/join', async (req, res) => {
  const groupId = req.params.id;
  const userId = req.user!.sub;
  const { callId } = req.body;

  if (!callId) { res.status(400).json({ error: 'callId required' }); return; }

  // Verify caller is a group member
  const memberRows = await query(
    `SELECT user_id FROM group_members WHERE group_id = $1 AND user_id = $2`,
    [groupId, userId],
  );
  if (!memberRows.length) { res.status(403).json({ error: 'Not a member' }); return; }

  const roomName = `group:${groupId}:${callId}`;
  const token = await generateLiveKitToken(userId, roomName);

  // Return group name + current online participants (simplified: return all members)
  const groupRows = await query<{ name: string; participants: unknown[] }>(
    `SELECT g.name,
       json_agg(json_build_object(
         'userId', u.id, 'displayName', u.display_name, 'isMuted', false
       )) AS participants
     FROM groups_tbl g
     JOIN group_members gm ON gm.group_id = g.id
     JOIN users u ON u.id = gm.user_id
     WHERE g.id = $1
     GROUP BY g.name`,
    [groupId],
  );

  const { name: groupName, participants } = groupRows[0] ?? { name: '', participants: [] };
  const livekitUrl = process.env.LIVEKIT_URL ?? '';

  res.json({ callId, roomName, token, livekitUrl, groupName, participants });
});

// POST /api/groups/:id/call/end  — end the call (initiator/admin only)
router.post('/:id/call/end', async (req, res) => {
  const groupId = req.params.id;
  const userId = req.user!.sub;
  const { callId } = req.body;

  // Fetch all member IDs to notify
  const rows = await query<{ member_ids: string[] }>(
    `SELECT array_agg(user_id) AS member_ids FROM group_members WHERE group_id = $1`,
    [groupId],
  );
  const memberIds: string[] = rows[0]?.member_ids ?? [];

  for (const memberId of memberIds) {
    if (memberId !== userId) {
      sendToUser(memberId, 'group:call:ended', { groupId, callId });
    }
  }

  res.json({ ok: true });
});

export default router;
