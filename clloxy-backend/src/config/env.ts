import { z } from 'zod';
import dotenv from 'dotenv';
dotenv.config();

const envSchema = z.object({
  PORT: z.string().default('3000'),
  NODE_ENV: z.enum(['development', 'production', 'test']).default('development'),
  // PostgreSQL / Supabase
  DATABASE_URL: z.string().min(1),
  // JWT
  JWT_SECRET: z.string().min(32),
  JWT_ACCESS_EXPIRES_IN: z.string().default('15m'),
  JWT_REFRESH_EXPIRES_IN: z.string().default('30d'),
  // Twilio OTP
  TWILIO_ACCOUNT_SID: z.string().min(1),
  TWILIO_AUTH_TOKEN: z.string().min(1),
  TWILIO_PHONE_NUMBER: z.string().min(1),
  TWILIO_ALPHA_SENDER: z.string().optional(),
  OTP_EXPIRY_MINUTES: z.string().default('5'),
  // Cloudflare R2
  R2_ACCOUNT_ID: z.string().optional(),
  R2_ACCESS_KEY_ID: z.string().optional(),
  R2_SECRET_ACCESS_KEY: z.string().optional(),
  R2_BUCKET_NAME: z.string().default('clloxy-media'),
  // WebRTC / TURN
  TURN_SERVER_URL: z.string().optional(),
  TURN_SECRET: z.string().optional(),
  // Push
  FIREBASE_PROJECT_ID: z.string().optional(),
  FIREBASE_PRIVATE_KEY: z.string().optional(),
  FIREBASE_CLIENT_EMAIL: z.string().optional(),
  APNS_KEY_ID: z.string().optional(),
  APNS_TEAM_ID: z.string().optional(),
  APNS_KEY_CONTENT: z.string().optional(), // base64-encoded .p8 key (replaces file path)
  APNS_BUNDLE_ID: z.string().default('com.clloxy.app'),
  APNS_PRODUCTION: z.string().default('false'),
  // Resend Email
  RESEND_API_KEY: z.string().optional(),
  RESEND_FROM_EMAIL: z.string().default('no-reply@clloxy.com'),
  RESEND_FROM_NAME: z.string().default('Clloxy'),
  // Rate limiting
  RATE_LIMIT_WINDOW_MS: z.string().default('900000'),
  RATE_LIMIT_MAX_REQUESTS: z.string().default('100'),
  // Upstash Redis (distributed rate limiting + presence + token revocation)
  UPSTASH_REDIS_REST_URL: z.string().optional(),
  UPSTASH_REDIS_REST_TOKEN: z.string().optional(),
  // Logging
  LOG_LEVEL: z.string().default('info'),
  // DB SSL
  DB_SSL_CA: z.string().optional(), // Supabase root CA PEM
  // LiveKit (group calls)
  LIVEKIT_API_KEY: z.string().optional(),
  LIVEKIT_API_SECRET: z.string().optional(),
  // Sentry
  SENTRY_DSN: z.string().optional(),
});

const parsed = envSchema.safeParse(process.env);
if (!parsed.success) {
  console.error('Invalid environment variables:');
  console.error(parsed.error.format());
  process.exit(1);
}
export const env = parsed.data;
export type Env = typeof env;
