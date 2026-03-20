import { query, execute, transaction } from '../db/connection';

export interface RegisterDeviceInput {
  userId: string;
  registrationId: number;
  identityKeyPublic: Buffer;
  signedPreKeyId: number;
  signedPreKeyPublic: Buffer;
  signedPreKeySignature: Buffer;
  oneTimePreKeys: Array<{ keyId: number; publicKey: Buffer }>;
  pushToken?: string;
  pushPlatform?: 'FCM' | 'APNS';
}

export const deviceService = {
  async registerDevice(input: RegisterDeviceInput): Promise<string> {
    let deviceId = '';

    await transaction(async (client) => {
      const result = await client.query<{ id: string }>(
        `INSERT INTO devices
           (user_id, registration_id, identity_key_public,
            signed_pre_key_id, signed_pre_key_public, signed_pre_key_signature,
            push_token, push_platform, linked_at)
         VALUES ($1, $2, $3, $4, $5, $6, $7, $8, NOW())
         RETURNING id`,
        [
          input.userId,
          input.registrationId,
          input.identityKeyPublic,
          input.signedPreKeyId,
          input.signedPreKeyPublic,
          input.signedPreKeySignature,
          input.pushToken ?? null,
          input.pushPlatform ?? null,
        ],
      );
      deviceId = result.rows[0].id;

      for (const k of input.oneTimePreKeys) {
        await client.query(
          `INSERT INTO one_time_pre_keys (key_id, public_key, device_id) VALUES ($1, $2, $3)`,
          [k.keyId, k.publicKey, deviceId],
        );
      }
    });

    return deviceId;
  },

  async getPreKeyBundle(userId: string): Promise<object | null> {
    const deviceRows = await query<{
      id: string;
      registration_id: number;
      identity_key_public: Buffer;
      signed_pre_key_id: number;
      signed_pre_key_public: Buffer;
      signed_pre_key_signature: Buffer;
    }>(
      `SELECT id, registration_id, identity_key_public,
              signed_pre_key_id, signed_pre_key_public, signed_pre_key_signature
       FROM devices WHERE user_id = $1 LIMIT 1`,
      [userId],
    );

    if (!deviceRows.length) return null;
    const device = deviceRows[0];

    const opkRows = await query<{ id: string; key_id: number; public_key: Buffer }>(
      `SELECT id, key_id, public_key FROM one_time_pre_keys
       WHERE device_id = $1 AND used_at IS NULL
       ORDER BY key_id ASC LIMIT 1`,
      [device.id],
    );

    const opk = opkRows[0] ?? null;

    if (opk) {
      await execute(
        `UPDATE one_time_pre_keys SET used_at = NOW() WHERE id = $1`,
        [opk.id],
      );
    }

    const countRows = await query<{ cnt: string }>(
      `SELECT COUNT(*) AS cnt FROM one_time_pre_keys WHERE device_id = $1 AND used_at IS NULL`,
      [device.id],
    );
    const remainingCount = parseInt(countRows[0]?.cnt ?? '0', 10);

    return {
      deviceId: device.id,
      registrationId: device.registration_id,
      identityKey: device.identity_key_public.toString('base64'),
      signedPreKey: {
        keyId: device.signed_pre_key_id,
        publicKey: device.signed_pre_key_public.toString('base64'),
        signature: device.signed_pre_key_signature.toString('base64'),
      },
      oneTimePreKey: opk
        ? { keyId: opk.key_id, publicKey: opk.public_key.toString('base64') }
        : null,
      remainingOneTimePreKeys: remainingCount,
    };
  },

  async replenishPreKeys(
    deviceId: string,
    keys: Array<{ keyId: number; publicKey: Buffer }>,
  ): Promise<void> {
    for (const k of keys) {
      try {
        await execute(
          `INSERT INTO one_time_pre_keys (key_id, public_key, device_id) VALUES ($1, $2, $3)`,
          [k.keyId, k.publicKey, deviceId],
        );
      } catch (err: any) {
        // 23505 = unique_violation — skip duplicate key
        if (err.code !== '23505') throw err;
      }
    }
  },

  async getPreKeyCount(deviceId: string): Promise<number> {
    const rows = await query<{ cnt: string }>(
      `SELECT COUNT(*) AS cnt FROM one_time_pre_keys WHERE device_id = $1 AND used_at IS NULL`,
      [deviceId],
    );
    return parseInt(rows[0]?.cnt ?? '0', 10);
  },
};
