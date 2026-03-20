import express, { Router } from 'express';
import twilio from 'twilio';
import { env } from '../config/env';
import { logger } from '../config/logger';

const router = Router();

/**
 * POST /api/webhooks/twilio
 * Receives Twilio SMS delivery status callbacks.
 * Validates the X-Twilio-Signature to ensure the request is genuine.
 *
 * Note: requires app.set('trust proxy', 1) so req.protocol reflects
 * the real scheme when behind Railway's TLS terminator.
 */
router.post(
  '/twilio',
  express.urlencoded({ extended: false }),
  async (req, res) => {
    const signature = req.headers['x-twilio-signature'] as string | undefined;
    const url = `${req.protocol}://${req.get('host')}${req.originalUrl}`;

    if (!signature || !twilio.validateRequest(env.TWILIO_AUTH_TOKEN, signature, url, req.body as Record<string, string>)) {
      res.status(403).json({ error: 'Invalid Twilio signature' });
      return;
    }

    const { MessageSid, MessageStatus, To } = req.body as Record<string, string>;
    logger.info({ MessageSid, MessageStatus, To }, '[Twilio] Delivery status update');

    // Acknowledge Twilio expects empty TwiML response
    res.status(200).set('Content-Type', 'text/xml').send('<Response/>');
  },
);

export default router;
