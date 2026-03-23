import * as dotenv from "dotenv";
import * as path from "path";

dotenv.config({ path: path.resolve(__dirname, "../../../clloxy-backend/.env") });

import { Server } from "@modelcontextprotocol/sdk/server/index.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import {
  CallToolRequestSchema,
  ListToolsRequestSchema,
  Tool,
} from "@modelcontextprotocol/sdk/types.js";
import { Resend } from "resend";

const RESEND_API_KEY = process.env.RESEND_API_KEY ?? "";
const RESEND_FROM_EMAIL = process.env.RESEND_FROM_EMAIL ?? "noreply@clloxy.com";

if (!RESEND_API_KEY) {
  console.error("ERROR: RESEND_API_KEY is not set in environment.");
  process.exit(1);
}

const resend = new Resend(RESEND_API_KEY);

// ---------------------------------------------------------------------------
// Design system constants
// ---------------------------------------------------------------------------
const DS = {
  bg: "#0A0A0A",
  card: "#111111",
  border: "#1E1E1E",
  primary: "#1A73E8",
  primaryGlow: "rgba(26, 115, 232, 0.15)",
  textPrimary: "#FFFFFF",
  textSecondary: "#8A8A8A",
  success: "#00C896",
  error: "#FF4444",
  font: "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif",
};

// ---------------------------------------------------------------------------
// Template builder helpers
// ---------------------------------------------------------------------------
function wrapInLayout(title: string, bodyRows: string): string {
  return `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>${title}</title>
</head>
<body style="margin:0;padding:0;background:${DS.bg};font-family:${DS.font};">
  <table width="100%" cellpadding="0" cellspacing="0" style="background:${DS.bg};min-height:100vh;">
    <tr>
      <td align="center" style="padding:40px 20px;">

        <table width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:${DS.card};border-radius:16px;border:1px solid ${DS.border};overflow:hidden;">

          <!-- Header -->
          <tr>
            <td style="background:linear-gradient(135deg,#0D47A1 0%,#1A73E8 50%,#42A5F5 100%);padding:32px 40px;text-align:center;">
              <div style="display:inline-block;width:48px;height:48px;background:rgba(255,255,255,0.15);border-radius:12px;line-height:48px;font-size:24px;margin-bottom:12px;">&#128274;</div>
              <div style="color:#FFFFFF;font-size:24px;font-weight:700;letter-spacing:-0.5px;">Clloxy</div>
              <div style="color:rgba(255,255,255,0.6);font-size:13px;margin-top:4px;">Secure Messaging</div>
            </td>
          </tr>

          ${bodyRows}

          <!-- Footer -->
          <tr>
            <td style="padding:24px 40px;border-top:1px solid ${DS.border};text-align:center;">
              <p style="color:#555555;font-size:12px;margin:0 0 8px;">
                This email was sent by Clloxy &middot; <a href="https://clloxy.com" style="color:${DS.primary};text-decoration:none;">clloxy.com</a>
              </p>
              <p style="color:#444444;font-size:11px;margin:0;">
                If you didn't request this, you can safely ignore this email.
              </p>
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>
</html>`;
}

function buildWelcomeHtml(displayName: string): string {
  const body = `
  <tr>
    <td style="padding:40px 40px 32px;">
      <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 12px;">Welcome to Clloxy, ${displayName} &#128075;</h1>
      <p style="color:#8A8A8A;font-size:15px;line-height:1.6;margin:0 0 28px;">
        Your account is ready. Clloxy uses end-to-end encryption &mdash; only you and the people you message can read your conversations.
      </p>
      <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:32px;">
        <tr><td style="padding:10px 0;border-bottom:1px solid #1E1E1E;">
          <span style="color:#1A73E8;font-size:16px;margin-right:12px;">&#128272;</span>
          <span style="color:#FFFFFF;font-size:14px;font-weight:600;">End-to-End Encrypted</span>
          <span style="color:#8A8A8A;font-size:13px;display:block;margin-left:28px;margin-top:2px;">Every message, every call. Always.</span>
        </td></tr>
        <tr><td style="padding:10px 0;border-bottom:1px solid #1E1E1E;">
          <span style="color:#1A73E8;font-size:16px;margin-right:12px;">&#127897;&#65039;</span>
          <span style="color:#FFFFFF;font-size:14px;font-weight:600;">Voice &amp; Video Calls</span>
          <span style="color:#8A8A8A;font-size:13px;display:block;margin-left:28px;margin-top:2px;">Crystal clear, fully encrypted.</span>
        </td></tr>
        <tr><td style="padding:10px 0;">
          <span style="color:#1A73E8;font-size:16px;margin-right:12px;">&#128241;</span>
          <span style="color:#FFFFFF;font-size:14px;font-weight:600;">Multi-Device</span>
          <span style="color:#8A8A8A;font-size:13px;display:block;margin-left:28px;margin-top:2px;">Your messages follow you everywhere.</span>
        </td></tr>
      </table>
      <table width="100%" cellpadding="0" cellspacing="0">
        <tr><td align="center" style="padding-bottom:16px;">
          <a href="https://clloxy-app-redirect.sumitsheokand347.workers.dev" style="display:inline-block;background:linear-gradient(135deg,#1A73E8,#42A5F5);color:#FFFFFF;font-size:15px;font-weight:600;text-decoration:none;padding:14px 40px;border-radius:10px;letter-spacing:0.2px;">Open Clloxy</a>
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

  return wrapInLayout("Welcome to Clloxy", body);
}

function buildOtpHtml(code: string, purpose: "REGISTER" | "LOGIN"): string {
  const purposeTitle =
    purpose === "REGISTER" ? "Verify your email" : "Sign-in verification";
  const purposeAction =
    purpose === "REGISTER"
      ? "complete your registration"
      : "confirm your sign-in";

  const body = `
  <tr>
    <td style="padding:40px 40px 32px;">
      <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 8px;">${purposeTitle}</h1>
      <p style="color:#8A8A8A;font-size:15px;line-height:1.6;margin:0 0 32px;">Use the code below to ${purposeAction}. This code expires in <strong style="color:#FFFFFF;">5 minutes</strong> — enter it promptly.</p>
      <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:32px;">
        <tr><td align="center">
          <div style="display:inline-block;background:rgba(26,115,232,0.1);border:1px solid rgba(26,115,232,0.3);border-radius:12px;padding:20px 48px;">
            <span style="color:#1A73E8;font-size:48px;font-weight:800;letter-spacing:16px;font-variant-numeric:tabular-nums;">${code}</span>
          </div>
        </td></tr>
      </table>
      <table width="100%" cellpadding="0" cellspacing="0" style="background:rgba(255,68,68,0.06);border:1px solid rgba(255,68,68,0.15);border-radius:10px;">
        <tr><td style="padding:14px 18px;">
          <span style="color:#FF4444;font-size:13px;font-weight:600;">&#9888;&#65039; Never share this code</span>
          <span style="color:#8A8A8A;font-size:13px;display:block;margin-top:2px;">Clloxy will never ask for your verification code.</span>
        </td></tr>
      </table>
    </td>
  </tr>`;

  return wrapInLayout(purposeTitle, body);
}

function buildSecurityAlertHtml(
  deviceInfo: string,
  ipAddress: string,
  timestamp: string
): string {
  const body = `
  <tr>
    <td style="padding:40px 40px 32px;">
      <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:24px;">
        <tr><td>
          <span style="display:inline-block;background:rgba(255,153,0,0.1);border:1px solid rgba(255,153,0,0.3);color:#FF9900;font-size:12px;font-weight:700;padding:4px 12px;border-radius:20px;letter-spacing:0.5px;text-transform:uppercase;">Security Alert</span>
        </td></tr>
      </table>
      <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 8px;">New device signed in</h1>
      <p style="color:#8A8A8A;font-size:15px;line-height:1.6;margin:0 0 28px;">Your Clloxy account was accessed from a new device. If this was you, no action needed.</p>
      <table width="100%" cellpadding="0" cellspacing="0" style="background:#0D0D0D;border:1px solid #1E1E1E;border-radius:10px;margin-bottom:28px;">
        <tr><td style="padding:20px 24px;">
          <table width="100%" cellpadding="0" cellspacing="0">
            <tr>
              <td style="padding:6px 0;border-bottom:1px solid #1A1A1A;">
                <span style="color:#555;font-size:12px;text-transform:uppercase;letter-spacing:0.8px;">Device</span>
                <span style="color:#FFFFFF;font-size:14px;float:right;">${deviceInfo}</span>
              </td>
            </tr>
            <tr>
              <td style="padding:6px 0;border-bottom:1px solid #1A1A1A;">
                <span style="color:#555;font-size:12px;text-transform:uppercase;letter-spacing:0.8px;">IP Address</span>
                <span style="color:#FFFFFF;font-size:14px;float:right;">${ipAddress}</span>
              </td>
            </tr>
            <tr>
              <td style="padding:6px 0;">
                <span style="color:#555;font-size:12px;text-transform:uppercase;letter-spacing:0.8px;">Time</span>
                <span style="color:#FFFFFF;font-size:14px;float:right;">${timestamp}</span>
              </td>
            </tr>
          </table>
        </td></tr>
      </table>
      <table width="100%" cellpadding="0" cellspacing="0">
        <tr><td>
          <a href="https://clloxy.com/security" style="display:block;background:rgba(255,68,68,0.1);border:1px solid rgba(255,68,68,0.35);color:#FF4444;font-size:14px;font-weight:700;text-decoration:none;padding:14px 28px;border-radius:9px;text-align:center;">This wasn't me &mdash; Secure my account</a>
        </td></tr>
      </table>
    </td>
  </tr>`;

  return wrapInLayout("Security Alert — New Device Sign-in", body);
}

function buildAccountLockedHtml(reason: string): string {
  const body = `
  <tr>
    <td style="padding:40px 40px 32px;">
      <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:24px;">
        <tr><td>
          <span style="display:inline-block;background:rgba(255,68,68,0.1);border:1px solid rgba(255,68,68,0.3);color:#FF4444;font-size:12px;font-weight:700;padding:4px 12px;border-radius:20px;letter-spacing:0.5px;text-transform:uppercase;">Account Locked</span>
        </td></tr>
      </table>
      <h1 style="color:#FFFFFF;font-size:22px;font-weight:700;margin:0 0 8px;">Your account has been locked</h1>
      <p style="color:#8A8A8A;font-size:15px;line-height:1.6;margin:0 0 24px;">For your security, your Clloxy account has been temporarily locked.</p>
      <table width="100%" cellpadding="0" cellspacing="0" style="background:rgba(255,68,68,0.06);border:1px solid rgba(255,68,68,0.15);border-radius:10px;margin-bottom:28px;">
        <tr><td style="padding:16px 20px;">
          <span style="color:#8A8A8A;font-size:14px;">Reason: </span>
          <span style="color:#FFFFFF;font-size:14px;font-weight:600;">${reason}</span>
        </td></tr>
      </table>
      <p style="color:#8A8A8A;font-size:14px;line-height:1.6;margin:0 0 16px;">To unlock your account, follow these steps:</p>
      <table width="100%" cellpadding="0" cellspacing="0" style="margin-bottom:24px;">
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
      <a href="https://clloxy.com" style="display:inline-block;background:linear-gradient(135deg,#1A73E8,#42A5F5);color:#FFFFFF;font-size:15px;font-weight:600;text-decoration:none;padding:14px 40px;border-radius:10px;">Unlock Account</a>
    </td>
  </tr>`;

  return wrapInLayout("Your Clloxy Account Has Been Locked", body);
}

// ---------------------------------------------------------------------------
// Tool definitions
// ---------------------------------------------------------------------------
const TOOLS: Tool[] = [
  {
    name: "send_email",
    description: "Send a raw email via Resend",
    inputSchema: {
      type: "object",
      properties: {
        to: {
          type: "string",
          description: "Recipient email address",
        },
        subject: {
          type: "string",
          description: "Email subject line",
        },
        html: {
          type: "string",
          description: "HTML body of the email",
        },
      },
      required: ["to", "subject", "html"],
    },
  },
  {
    name: "send_welcome",
    description: "Send a branded welcome email to a newly registered Clloxy user",
    inputSchema: {
      type: "object",
      properties: {
        to: {
          type: "string",
          description: "Recipient email address",
        },
        displayName: {
          type: "string",
          description: "User's display name",
        },
      },
      required: ["to", "displayName"],
    },
  },
  {
    name: "send_otp",
    description: "Send an OTP verification code email",
    inputSchema: {
      type: "object",
      properties: {
        to: {
          type: "string",
          description: "Recipient email address",
        },
        code: {
          type: "string",
          description: "The OTP verification code",
        },
        purpose: {
          type: "string",
          enum: ["REGISTER", "LOGIN"],
          description: "The purpose of the OTP: REGISTER or LOGIN",
        },
      },
      required: ["to", "code", "purpose"],
    },
  },
  {
    name: "send_security_alert",
    description: "Send a security alert email when a new device signs in",
    inputSchema: {
      type: "object",
      properties: {
        to: {
          type: "string",
          description: "Recipient email address",
        },
        deviceInfo: {
          type: "string",
          description: "Description of the device (e.g. Chrome on Windows 11)",
        },
        ipAddress: {
          type: "string",
          description: "IP address of the new device",
        },
        timestamp: {
          type: "string",
          description: "Human-readable timestamp of the sign-in event",
        },
      },
      required: ["to", "deviceInfo", "ipAddress", "timestamp"],
    },
  },
  {
    name: "send_account_locked",
    description: "Send an account locked notification email",
    inputSchema: {
      type: "object",
      properties: {
        to: {
          type: "string",
          description: "Recipient email address",
        },
        reason: {
          type: "string",
          description: "Reason why the account was locked",
        },
      },
      required: ["to", "reason"],
    },
  },
  {
    name: "list_emails",
    description: "List recent emails sent via Resend",
    inputSchema: {
      type: "object",
      properties: {},
      required: [],
    },
  },
  {
    name: "get_domains",
    description: "List verified domains on the Resend account",
    inputSchema: {
      type: "object",
      properties: {},
      required: [],
    },
  },
];

// ---------------------------------------------------------------------------
// MCP server setup
// ---------------------------------------------------------------------------
const server = new Server(
  { name: "clloxy-resend-mcp", version: "1.0.0" },
  { capabilities: { tools: {} } }
);

server.setRequestHandler(ListToolsRequestSchema, async () => ({
  tools: TOOLS,
}));

server.setRequestHandler(CallToolRequestSchema, async (request) => {
  const { name, arguments: args } = request.params;

  try {
    switch (name) {
      // -----------------------------------------------------------------------
      case "send_email": {
        const { to, subject, html } = args as {
          to: string;
          subject: string;
          html: string;
        };

        const result = await resend.emails.send({
          from: RESEND_FROM_EMAIL,
          to,
          subject,
          html,
        });

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to send email: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        return {
          content: [
            {
              type: "text",
              text: `Email sent successfully. ID: ${result.data?.id}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "send_welcome": {
        const { to, displayName } = args as {
          to: string;
          displayName: string;
        };

        const html = buildWelcomeHtml(displayName);

        const result = await resend.emails.send({
          from: RESEND_FROM_EMAIL,
          to,
          subject: `Welcome to Clloxy, ${displayName}!`,
          html,
        });

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to send welcome email: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        return {
          content: [
            {
              type: "text",
              text: `Welcome email sent to ${to}. ID: ${result.data?.id}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "send_otp": {
        const { to, code, purpose } = args as {
          to: string;
          code: string;
          purpose: "REGISTER" | "LOGIN";
        };

        const html = buildOtpHtml(code, purpose);
        const subjectMap: Record<string, string> = {
          REGISTER: "Verify your Clloxy account",
          LOGIN: "Your Clloxy sign-in code",
        };

        const result = await resend.emails.send({
          from: RESEND_FROM_EMAIL,
          to,
          subject: subjectMap[purpose],
          html,
        });

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to send OTP email: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        return {
          content: [
            {
              type: "text",
              text: `OTP email (${purpose}) sent to ${to}. ID: ${result.data?.id}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "send_security_alert": {
        const { to, deviceInfo, ipAddress, timestamp } = args as {
          to: string;
          deviceInfo: string;
          ipAddress: string;
          timestamp: string;
        };

        const html = buildSecurityAlertHtml(deviceInfo, ipAddress, timestamp);

        const result = await resend.emails.send({
          from: RESEND_FROM_EMAIL,
          to,
          subject: "Security Alert: New device signed in to Clloxy",
          html,
        });

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to send security alert: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        return {
          content: [
            {
              type: "text",
              text: `Security alert sent to ${to}. ID: ${result.data?.id}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "send_account_locked": {
        const { to, reason } = args as {
          to: string;
          reason: string;
        };

        const html = buildAccountLockedHtml(reason);

        const result = await resend.emails.send({
          from: RESEND_FROM_EMAIL,
          to,
          subject: "Your Clloxy account has been locked",
          html,
        });

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to send account locked email: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        return {
          content: [
            {
              type: "text",
              text: `Account locked email sent to ${to}. ID: ${result.data?.id}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "list_emails": {
        // Resend SDK does not expose an email list endpoint.
        // View sent emails at: https://resend.com/emails
        const formatted = "Resend does not support listing emails via API.\nView sent emails at: https://resend.com/emails";

        return {
          content: [
            {
              type: "text",
              text: formatted,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      case "get_domains": {
        const result = await resend.domains.list();

        if (result.error) {
          return {
            content: [
              {
                type: "text",
                text: `Failed to list domains: ${JSON.stringify(result.error)}`,
              },
            ],
            isError: true,
          };
        }

        const domains = result.data?.data ?? [];

        if (domains.length === 0) {
          return {
            content: [{ type: "text", text: "No verified domains found." }],
          };
        }

        const formatted = domains
          .map(
            (d) =>
              `Name: ${d.name} | Status: ${d.status} | Region: ${d.region} | ID: ${d.id}`
          )
          .join("\n");

        return {
          content: [
            {
              type: "text",
              text: `Verified domains (${domains.length}):\n\n${formatted}`,
            },
          ],
        };
      }

      // -----------------------------------------------------------------------
      default:
        return {
          content: [{ type: "text", text: `Unknown tool: ${name}` }],
          isError: true,
        };
    }
  } catch (err) {
    const message = err instanceof Error ? err.message : String(err);
    return {
      content: [{ type: "text", text: `Unexpected error: ${message}` }],
      isError: true,
    };
  }
});

// ---------------------------------------------------------------------------
// Start
// ---------------------------------------------------------------------------
async function main(): Promise<void> {
  const transport = new StdioServerTransport();
  await server.connect(transport);
  console.error("Clloxy Resend MCP server running on stdio");
}

main().catch((err) => {
  console.error("Fatal error:", err);
  process.exit(1);
});
