import { query, execute, insertReturning } from '../../db/connection';
import { pushService } from '../../services/push.service';
import { send, sendToUser, AuthenticatedWs, userSockets } from '../server';

interface MessageSendPayload {
  recipientId: string;
  senderDeviceId: string;
  recipientDeviceId: string;
  ciphertext: string; // base64
  messageType: 'WHISPER' | 'PREKEY';
}

export function registerMessageHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  if (type === 'message:send') {
    handleMessageSend(ws, payload as MessageSendPayload).catch((err) => {
      console.error('message:send error:', err);
      send(ws, 'message:error', { error: 'Failed to send message' });
    });
  }
}

async function handleMessageSend(ws: AuthenticatedWs, p: MessageSendPayload): Promise<void> {
  const serverTimestamp = new Date();

  const messageId = await insertReturning(
    `INSERT INTO messages
       (sender_id, recipient_id, sender_device_id, recipient_device_id,
        ciphertext, message_type, server_timestamp)
     VALUES ($1, $2, $3, $4, $5, $6, $7)
     RETURNING id`,
    [
      ws.userId, p.recipientId, p.senderDeviceId, p.recipientDeviceId,
      Buffer.from(p.ciphertext, 'base64'), p.messageType, serverTimestamp,
    ],
  );

  send(ws, 'message:ack', { messageId, serverTimestamp });

  const recipientOnline = userSockets.has(p.recipientId);
  if (recipientOnline) {
    sendToUser(p.recipientId, 'message:deliver', {
      messageId,
      senderId: ws.userId,
      senderDeviceId: p.senderDeviceId,
      ciphertext: p.ciphertext,
      messageType: p.messageType,
      serverTimestamp,
    });

    await execute(
      `UPDATE messages SET delivered_at = NOW() WHERE id = $1`, [messageId],
    );
  } else {
    await pushService.sendNewMessagePush(p.recipientId);
  }

  const pkRows = await query<{ cnt: string }>(
    `SELECT COUNT(*) AS cnt FROM one_time_pre_keys WHERE device_id = $1 AND used_at IS NULL`,
    [p.senderDeviceId],
  );
  const count = parseInt(pkRows[0]?.cnt ?? '0', 10);
  if (count < 10) {
    send(ws, 'prekeys:low', { count });
  }
}
