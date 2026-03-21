import { query, execute } from '../db/connection';
import { sendToUser } from '../websocket/server';
import { logger } from '../config/logger';
import { mediaService } from './media.service';

let schedulerInterval: ReturnType<typeof setInterval> | null = null;

export function startScheduler(): void {
  if (schedulerInterval) return;

  schedulerInterval = setInterval(() => {
    processScheduledMessages().catch((err) =>
      logger.error({ err }, '[Scheduler] Error processing scheduled messages'),
    );
    cleanupExpiredData().catch((err) =>
      logger.error({ err }, '[Scheduler] Error during cleanup'),
    );
  }, 30_000);

  logger.info('[Scheduler] Message scheduler started (30s interval)');
}

export function stopScheduler(): void {
  if (schedulerInterval) {
    clearInterval(schedulerInterval);
    schedulerInterval = null;
  }
}

async function processScheduledMessages(): Promise<void> {
  const pending = await query<{
    id: string;
    sender_id: string;
    recipient_id: string | null;
    group_id: string | null;
    ciphertext: Buffer;
  }>(
    `SELECT id, sender_id, recipient_id, group_id, ciphertext
     FROM scheduled_messages
     WHERE scheduled_at <= NOW() AND sent_at IS NULL
     LIMIT 100`,
    [],
  );

  if (!pending.length) return;

  for (const msg of pending) {
    try {
      const ciphertextBase64 = msg.ciphertext.toString('base64');

      if (msg.recipient_id) {
        sendToUser(msg.recipient_id, 'message:deliver', {
          messageId: msg.id,
          senderId: msg.sender_id,
          ciphertext: ciphertextBase64,
          messageType: 'WHISPER',
          serverTimestamp: new Date(),
          scheduled: true,
        });
      } else if (msg.group_id) {
        const members = await query<{ user_id: string }>(
          `SELECT user_id FROM group_members WHERE group_id = $1 AND removed_at IS NULL AND user_id != $2`,
          [msg.group_id, msg.sender_id],
        );
        for (const m of members) {
          sendToUser(m.user_id, 'group:message:deliver', {
            messageId: msg.id,
            groupId: msg.group_id,
            senderId: msg.sender_id,
            ciphertext: ciphertextBase64,
            serverTimestamp: new Date(),
            scheduled: true,
          });
        }
      }

      await execute(
        `UPDATE scheduled_messages SET sent_at = NOW() WHERE id = $1`,
        [msg.id],
      );

      logger.info({ messageId: msg.id }, '[Scheduler] Delivered scheduled message');
    } catch (err) {
      logger.error({ err, messageId: msg.id }, '[Scheduler] Failed to deliver scheduled message');
    }
  }
}

async function cleanupExpiredData(): Promise<void> {
  // 1. Hard-delete messages whose disappear timer has fired
  const deletedMsgs = await execute(
    `DELETE FROM messages WHERE expires_at IS NOT NULL AND expires_at < NOW()`,
    [],
  );
  if (deletedMsgs > 0) logger.info({ count: deletedMsgs }, '[Scheduler] Deleted expired messages');

  // 2. Delete expired status posts (cascade deletes views + reactions)
  const deletedStatuses = await execute(
    `DELETE FROM user_status WHERE expires_at < NOW()`,
    [],
  );
  if (deletedStatuses > 0) logger.info({ count: deletedStatuses }, '[Scheduler] Deleted expired statuses');

  // 3. Delete expired media from R2 then the DB row
  const expiredMedia = await query<{ id: string; storage_key: string }>(
    `SELECT id, storage_key FROM media_attachments
     WHERE ttl_expires_at IS NOT NULL AND ttl_expires_at < NOW()
     LIMIT 50`,
    [],
  );
  for (const media of expiredMedia) {
    try {
      await mediaService.deleteObject(media.storage_key);
      await execute(`DELETE FROM media_attachments WHERE id = $1`, [media.id]);
    } catch (err) {
      logger.error({ err, mediaId: media.id }, '[Scheduler] Failed to delete expired media');
    }
  }
  if (expiredMedia.length > 0)
    logger.info({ count: expiredMedia.length }, '[Scheduler] Deleted expired media attachments');

  // 4. Mark expired live location shares as ended
  const endedLiveLocations = await execute(
    `UPDATE live_locations SET ended_at = NOW()
     WHERE expires_at < NOW() AND ended_at IS NULL`,
    [],
  );
  if (endedLiveLocations > 0)
    logger.info({ count: endedLiveLocations }, '[Scheduler] Ended expired live location shares');
}
