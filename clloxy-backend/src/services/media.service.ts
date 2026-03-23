import { S3Client, PutObjectCommand, GetObjectCommand, DeleteObjectCommand } from '@aws-sdk/client-s3';
import { getSignedUrl } from '@aws-sdk/s3-request-presigner';
import crypto from 'crypto';
import { env } from '../config/env';

const s3 = new S3Client({
  region: 'auto',
  endpoint: `https://${env.R2_ACCOUNT_ID}.r2.cloudflarestorage.com`,
  credentials: {
    accessKeyId: env.R2_ACCESS_KEY_ID ?? '',
    secretAccessKey: env.R2_SECRET_ACCESS_KEY ?? '',
  },
});

export const mediaService = {
  async getUploadUrl(
    uploaderId: string,
    mimeType: string,
  ): Promise<{ uploadUrl: string; mediaId: string; storageKey: string }> {
    const mediaId = crypto.randomUUID();
    const ext = mimeType.split('/')[1]?.split(';')[0] ?? 'bin';
    const storageKey = `${uploaderId}/${mediaId}.${ext}.enc`;

    const command = new PutObjectCommand({
      Bucket: env.R2_BUCKET_NAME,
      Key: storageKey,
      ContentType: 'application/octet-stream', // Always encrypted binary
    });

    const uploadUrl = await getSignedUrl(s3, command, { expiresIn: 300 }); // 5 min

    return { uploadUrl, mediaId, storageKey };
  },

  async getDownloadUrl(storageKey: string): Promise<string> {
    const command = new GetObjectCommand({ Bucket: env.R2_BUCKET_NAME, Key: storageKey });
    return getSignedUrl(s3, command, { expiresIn: 300 });
  },

  async deleteObject(storageKey: string): Promise<void> {
    await s3.send(new DeleteObjectCommand({ Bucket: env.R2_BUCKET_NAME, Key: storageKey }));
  },
};
