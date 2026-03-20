import * as admin from 'firebase-admin';
import { query, execute } from '../db/connection';
import { getFirebaseApp } from '../config/firebase';

// Push notification service — sends ZERO plaintext in payload
// Payload is only: { type: "new_message" }
// Client fetches actual messages via authenticated API after receiving push
export const pushService = {
  async sendNewMessagePush(recipientUserId: string): Promise<void> {
    const devices = await query<{ push_token: string; push_platform: string }>(
      `SELECT push_token, push_platform FROM devices
       WHERE user_id = $1 AND push_token IS NOT NULL`,
      [recipientUserId],
    );

    for (const device of devices) {
      if (!device.push_token || !device.push_platform) continue;

      if (device.push_platform === 'FCM') {
        await sendFcmPush(device.push_token);
      } else if (device.push_platform === 'APNS') {
        await sendApnsPush(device.push_token);
      }
    }
  },
};

async function sendFcmPush(token: string): Promise<void> {
  const firebaseApp = getFirebaseApp();
  if (!firebaseApp) return;

  const message: admin.messaging.Message = {
    token,
    data: { type: 'new_message' },
    android: { priority: 'high' },
  };

  try {
    const messageId = await admin.messaging(firebaseApp).send(message);
    console.log(`[FCM] Sent to ${token.slice(0, 8)}... → ${messageId}`);
  } catch (err: any) {
    if (
      err?.errorInfo?.code === 'messaging/registration-token-not-registered' ||
      err?.errorInfo?.code === 'messaging/invalid-registration-token'
    ) {
      await execute(
        `UPDATE devices SET push_token = NULL WHERE push_token = $1`,
        [token],
      );
      console.warn(`[FCM] Stale token removed: ${token.slice(0, 8)}...`);
    } else {
      console.error(`[FCM] Failed to send push:`, err?.errorInfo?.code ?? err);
    }
  }
}

async function sendApnsPush(token: string): Promise<void> {
  // APNs — content-available: 1, no alert body (silent push)
  // TODO: implement with node-apn when APNS_KEY_ID / APNS_TEAM_ID / APNS_KEY_PATH are set
  console.log(`[APNs] Push not yet implemented for token ${token.slice(0, 8)}...`);
}
