import * as admin from 'firebase-admin';
import { query, execute } from '../db/connection';
import { getFirebaseApp } from '../config/firebase';
import { env } from '../config/env';
import { logger } from '../config/logger';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const apn = require('node-apn') as typeof import('node-apn');

// Push notification service — sends ZERO plaintext in payload.
// Payload only: { type: "new_message" }
// Client fetches actual messages via authenticated API after receiving push.

let apnsProvider: InstanceType<typeof apn.Provider> | null = null;

function getApnsProvider(): InstanceType<typeof apn.Provider> | null {
  if (apnsProvider) return apnsProvider;
  if (!env.APNS_KEY_CONTENT || !env.APNS_KEY_ID || !env.APNS_TEAM_ID) return null;

  apnsProvider = new apn.Provider({
    token: {
      key: Buffer.from(env.APNS_KEY_CONTENT, 'base64').toString('utf-8'),
      keyId: env.APNS_KEY_ID,
      teamId: env.APNS_TEAM_ID,
    },
    production: env.APNS_PRODUCTION === 'true',
  });
  return apnsProvider;
}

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
    logger.debug({ token: token.slice(0, 8), messageId }, '[FCM] Push sent');
  } catch (err: unknown) {
    const code = (err as { errorInfo?: { code?: string } })?.errorInfo?.code;
    if (
      code === 'messaging/registration-token-not-registered' ||
      code === 'messaging/invalid-registration-token'
    ) {
      await execute(
        `UPDATE devices SET push_token = NULL WHERE push_token = $1`,
        [token],
      );
      logger.warn({ token: token.slice(0, 8) }, '[FCM] Stale token removed');
    } else {
      logger.error({ err, code }, '[FCM] Failed to send push');
    }
  }
}

async function sendApnsPush(token: string): Promise<void> {
  const provider = getApnsProvider();
  if (!provider) {
    logger.warn({ token: token.slice(0, 8) }, '[APNs] Provider not configured — skipping push');
    return;
  }

  const notification = new apn.Notification();
  notification.contentAvailable = true; // silent push — no alert body
  notification.topic = env.APNS_BUNDLE_ID;
  notification.payload = { type: 'new_message' };

  try {
    const result = await provider.send(notification, token);
    if (result.failed.length) {
      const reason = result.failed[0]?.response?.reason;
      if (reason === 'BadDeviceToken' || reason === 'Unregistered') {
        await execute(
          `UPDATE devices SET push_token = NULL WHERE push_token = $1`,
          [token],
        );
        logger.warn({ token: token.slice(0, 8), reason }, '[APNs] Stale token removed');
      } else {
        logger.error({ token: token.slice(0, 8), reason }, '[APNs] Push failed');
      }
    } else {
      logger.debug({ token: token.slice(0, 8) }, '[APNs] Push sent');
    }
  } catch (err) {
    logger.error({ err }, '[APNs] Send error');
  }
}
