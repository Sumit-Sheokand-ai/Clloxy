import { Resend } from 'resend';
import { env } from '../config/env';

let resend: Resend | null = null;

function getClient(): Resend | null {
  if (!env.RESEND_API_KEY) {
    return null;
  }
  if (!resend) {
    resend = new Resend(env.RESEND_API_KEY);
  }
  return resend;
}

function buildEmail(title: string, bodyHtml: string): string {
  return `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width,initial-scale=1.0">
  <title>${title}</title>
</head>
<body style="margin:0;padding:0;background:#0A0A0A;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;">
  <table width="100%" cellpadding="0" cellspacing="0" style="background:#0A0A0A;min-height:100vh;">
    <tr>
      <td align="center" style="padding:40px 20px;">
        <table width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#111111;border-radius:16px;border:1px solid #1E1E1E;overflow:hidden;">

          <!-- Header -->
          <tr>
            <td style="background:linear-gradient(135deg,#0D47A1 0%,#1A73E8 50%,#42A5F5 100%);padding:32px 40px;text-align:center;">
              <table width="100%" cellpadding="0" cellspacing="0">
                <tr>
                  <td align="center">
                    <div style="display:inline-block;width:52px;height:52px;background:rgba(255,255,255,0.15);border-radius:14px;text-align:center;line-height:52px;font-size:26px;margin-bottom:14px;">🔒</div>
                    <div style="color:#FFFFFF;font-size:26px;font-weight:800;letter-spacing:-0.5px;">Clloxy</div>
                    <div style="color:rgba(255,255,255,0.55);font-size:12px;margin-top:4px;letter-spacing:1px;text-transform:uppercase;">Secure Messaging</div>
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- Body -->
          ${bodyHtml}

          <!-- Footer -->
          <tr>
            <td style="padding:24px 40px;border-top:1px solid #1E1E1E;text-align:center;">
              <p style="color:#555555;font-size:12px;margin:0 0 6px;">
                Sent by Clloxy &middot; <a href="https://clloxy.com" style="color:#1A73E8;text-decoration:none;">clloxy.com</a>
              </p>
              <p style="color:#444444;font-size:11px;margin:0;">If you didn&apos;t request this, you can safely ignore it.</p>
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>
</html>`;
}

async function send(to: string, subject: string, html: string): Promise<void> {
  const client = getClient();
  if (!client) {
    console.warn('[Email] RESEND_API_KEY is not configured — skipping email send.');
    return;
  }

  const from = `${env.RESEND_FROM_NAME} <${env.RESEND_FROM_EMAIL}>`;

  const { error } = await client.emails.send({ from, to, subject, html });
  if (error) {
    console.error('[Email] Resend error:', error);
  }
}

export const emailService = {
  async sendWelcome(to: string, displayName: string): Promise<void> {
    const bodyHtml = `
<tr>
  <td style="padding:40px 40px 36px;">
    <h1 style="color:#FFFFFF;font-size:24px;font-weight:700;margin:0 0 10px;letter-spacing:-0.3px;">Welcome to Clloxy, ${displayName} 👋</h1>
    <p style="color:#8A8A8A;font-size:15px;line-height:1.7;margin:0 0 32px;">Your account is set up and ready. Every message and call on Clloxy is end-to-end encrypted — only you and the people you talk to can read or hear anything.</p>

    <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:36px;">
      <tr><td style="padding:14px 0;border-bottom:1px solid #1A1A1A;">
        <table width="100%"><tr>
          <td width="36" style="vertical-align:top;padding-top:2px;"><span style="font-size:18px;">🔐</span></td>
          <td><span style="color:#FFFFFF;font-size:14px;font-weight:600;display:block;">End-to-End Encrypted</span><span style="color:#555;font-size:13px;">Every message, voice note, and call. Always.</span></td>
        </tr></table>
      </td></tr>
      <tr><td style="padding:14px 0;border-bottom:1px solid #1A1A1A;">
        <table width="100%"><tr>
          <td width="36" style="vertical-align:top;padding-top:2px;"><span style="font-size:18px;">🎙️</span></td>
          <td><span style="color:#FFFFFF;font-size:14px;font-weight:600;display:block;">Voice &amp; Video Calls</span><span style="color:#555;font-size:13px;">Crystal clear quality, zero compromise on privacy.</span></td>
        </tr></table>
      </td></tr>
      <tr><td style="padding:14px 0;">
        <table width="100%"><tr>
          <td width="36" style="vertical-align:top;padding-top:2px;"><span style="font-size:18px;">👥</span></td>
          <td><span style="color:#FFFFFF;font-size:14px;font-weight:600;display:block;">Group Chats</span><span style="color:#555;font-size:13px;">Encrypted group conversations with forward secrecy.</span></td>
        </tr></table>
      </td></tr>
    </table>

    <table width="100%" cellpadding="0" cellspacing="0">
      <tr><td align="center" style="padding-bottom:16px;">
        <a href="https://clloxy-app-redirect.sumitsheokand347.workers.dev" style="display:inline-block;background:linear-gradient(135deg,#1565C0,#1A73E8 50%,#42A5F5);color:#FFFFFF;font-size:15px;font-weight:700;text-decoration:none;padding:15px 44px;border-radius:10px;letter-spacing:0.2px;box-shadow:0 4px 24px rgba(26,115,232,0.35);">Open Clloxy</a>
      </td></tr>
      <tr><td align="center">
        <table cellpadding="0" cellspacing="0">
          <tr>
            <td style="padding:0 6px;">
              <a href="https://clloxy-app-redirect.sumitsheokand347.workers.dev" style="display:inline-block;background:#000;color:#FFF;font-size:12px;font-weight:600;text-decoration:none;padding:8px 16px;border-radius:8px;border:1px solid #333;">&#63743; App Store</a>
            </td>
            <td style="padding:0 6px;">
              <a href="https://clloxy-app-redirect.sumitsheokand347.workers.dev" style="display:inline-block;background:#000;color:#FFF;font-size:12px;font-weight:600;text-decoration:none;padding:8px 16px;border-radius:8px;border:1px solid #333;">&#9654; Google Play</a>
            </td>
          </tr>
        </table>
      </td></tr>
    </table>
  </td>
</tr>`;

    const html = buildEmail('Welcome to Clloxy', bodyHtml);
    await send(to, `Welcome to Clloxy, ${displayName}!`, html);
  },

  async sendOtp(to: string, code: string, purpose: 'REGISTER' | 'LOGIN'): Promise<void> {
    const purposeTitle = purpose === 'REGISTER' ? 'Verify your email' : 'Sign-in verification code';
    const purposeAction = purpose === 'REGISTER' ? 'complete your registration' : 'sign in to your account';

    const bodyHtml = `
<tr>
  <td style="padding:40px 40px 36px;">
    <h1 style="color:#FFFFFF;font-size:24px;font-weight:700;margin:0 0 10px;">${purposeTitle}</h1>
    <p style="color:#8A8A8A;font-size:15px;line-height:1.7;margin:0 0 32px;">Use the code below to ${purposeAction}. It expires in <strong style="color:#FFFFFF;">5 minutes</strong> — enter it promptly.</p>

    <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:28px;">
      <tr><td align="center">
        <div style="display:inline-block;background:rgba(26,115,232,0.08);border:1px solid rgba(26,115,232,0.25);border-radius:14px;padding:22px 52px;">
          <span style="color:#1A73E8;font-size:48px;font-weight:900;letter-spacing:16px;font-variant-numeric:tabular-nums;">${code}</span>
        </div>
      </td></tr>
    </table>

    <table width="100%" cellpadding="0" cellspacing="0" style="background:rgba(255,68,68,0.05);border:1px solid rgba(255,68,68,0.12);border-radius:10px;">
      <tr><td style="padding:14px 20px;">
        <span style="color:#FF4444;font-size:13px;font-weight:700;">⚠️&nbsp; Never share this code</span>
        <span style="color:#555;font-size:13px;display:block;margin-top:3px;">Clloxy will never call or message you asking for a code.</span>
      </td></tr>
    </table>
  </td>
</tr>`;

    const html = buildEmail(purposeTitle, bodyHtml);
    await send(to, `Your Clloxy verification code: ${code}`, html);
  },

  async sendSecurityAlert(to: string, deviceInfo: string, ipAddress: string): Promise<void> {
    const timestamp = new Date().toUTCString();

    const bodyHtml = `
<tr>
  <td style="padding:40px 40px 36px;">
    <span style="display:inline-block;background:rgba(255,153,0,0.08);border:1px solid rgba(255,153,0,0.2);color:#FF9900;font-size:11px;font-weight:800;padding:4px 12px;border-radius:20px;letter-spacing:1px;text-transform:uppercase;margin-bottom:20px;">Security Alert</span>
    <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 10px;">New sign-in detected</h1>
    <p style="color:#8A8A8A;font-size:15px;line-height:1.7;margin:0 0 28px;">Your Clloxy account was accessed from a new device. If this was you, no action is needed.</p>

    <table width="100%" cellpadding="0" cellspacing="0" style="background:#0D0D0D;border:1px solid #1E1E1E;border-radius:12px;margin-bottom:28px;">
      <tr><td style="padding:8px 24px 8px;">
        <table width="100%" cellpadding="0" cellspacing="0">
          <tr><td style="padding:10px 0;border-bottom:1px solid #181818;">
            <span style="color:#444;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.8px;">Device</span>
            <span style="color:#FFFFFF;font-size:13px;font-weight:500;float:right;">${deviceInfo}</span>
          </td></tr>
          <tr><td style="padding:10px 0;border-bottom:1px solid #181818;">
            <span style="color:#444;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.8px;">IP Address</span>
            <span style="color:#FFFFFF;font-size:13px;font-weight:500;float:right;">${ipAddress}</span>
          </td></tr>
          <tr><td style="padding:10px 0;">
            <span style="color:#444;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.8px;">Time</span>
            <span style="color:#FFFFFF;font-size:13px;font-weight:500;float:right;">${timestamp}</span>
          </td></tr>
        </table>
      </td></tr>
    </table>

    <table width="100%" cellpadding="0" cellspacing="0">
      <tr><td>
        <a href="https://clloxy.com/security" style="display:block;background:rgba(255,68,68,0.1);border:1px solid rgba(255,68,68,0.35);color:#FF4444;font-size:14px;font-weight:700;text-decoration:none;padding:14px 28px;border-radius:9px;text-align:center;">This wasn&apos;t me — Secure my account</a>
      </td></tr>
    </table>
  </td>
</tr>`;

    const html = buildEmail('New sign-in detected', bodyHtml);
    await send(to, 'New sign-in to your Clloxy account', html);
  },

  async sendAccountLocked(to: string, reason: string): Promise<void> {
    const bodyHtml = `
<tr>
  <td style="padding:40px 40px 36px;">
    <span style="display:inline-block;background:rgba(255,68,68,0.08);border:1px solid rgba(255,68,68,0.2);color:#FF4444;font-size:11px;font-weight:800;padding:4px 12px;border-radius:20px;letter-spacing:1px;text-transform:uppercase;margin-bottom:20px;">Account Locked</span>
    <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 10px;">Your account has been locked</h1>
    <p style="color:#8A8A8A;font-size:15px;line-height:1.7;margin:0 0 24px;">For your security, Clloxy temporarily locked your account.</p>

    <table width="100%" cellpadding="0" cellspacing="0" style="background:rgba(255,68,68,0.05);border:1px solid rgba(255,68,68,0.12);border-radius:10px;margin-bottom:28px;">
      <tr><td style="padding:16px 20px;">
        <span style="color:#666;font-size:13px;">Reason: </span>
        <span style="color:#FFFFFF;font-size:14px;font-weight:600;">${reason}</span>
      </td></tr>
    </table>

    <p style="color:#8A8A8A;font-size:14px;line-height:1.7;margin:0 0 16px;">To unlock your account, follow these steps:</p>
    <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:28px;">
      <tr><td style="padding:8px 0;border-bottom:1px solid #1A1A1A;">
        <span style="color:#1A73E8;font-size:14px;font-weight:700;margin-right:10px;">1.</span>
        <span style="color:#FFFFFF;font-size:14px;">Open the Clloxy app on your phone</span>
      </td></tr>
      <tr><td style="padding:8px 0;border-bottom:1px solid #1A1A1A;">
        <span style="color:#1A73E8;font-size:14px;font-weight:700;margin-right:10px;">2.</span>
        <span style="color:#FFFFFF;font-size:14px;">Tap "Unlock Account" or enter your phone number</span>
      </td></tr>
      <tr><td style="padding:8px 0;">
        <span style="color:#1A73E8;font-size:14px;font-weight:700;margin-right:10px;">3.</span>
        <span style="color:#FFFFFF;font-size:14px;">Verify with the OTP sent to your phone</span>
      </td></tr>
    </table>

    <a href="https://clloxy.com" style="display:inline-block;background:linear-gradient(135deg,#1565C0,#1A73E8 50%,#42A5F5);color:#FFFFFF;font-size:15px;font-weight:700;text-decoration:none;padding:15px 44px;border-radius:10px;box-shadow:0 4px 24px rgba(26,115,232,0.35);">Unlock Account</a>
  </td>
</tr>`;

    const html = buildEmail('Your Clloxy account has been locked', bodyHtml);
    await send(to, 'Your Clloxy account has been locked', html);
  },
};
