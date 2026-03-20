import { Server } from '@modelcontextprotocol/sdk/server/index.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import {
  CallToolRequestSchema,
  ListToolsRequestSchema,
} from '@modelcontextprotocol/sdk/types.js';
import twilio from 'twilio';
import dotenv from 'dotenv';

dotenv.config({ path: '../../linkup-backend/.env' });

const client = twilio(process.env.TWILIO_ACCOUNT_SID!, process.env.TWILIO_AUTH_TOKEN!);

const server = new Server(
  { name: 'linkup-twilio-mcp', version: '1.0.0' },
  { capabilities: { tools: {} } },
);

server.setRequestHandler(ListToolsRequestSchema, async () => ({
  tools: [
    {
      name: 'send_sms',
      description: 'Send an SMS via Twilio. Uses "LinkUp" as sender where supported, falls back to phone number.',
      inputSchema: {
        type: 'object',
        properties: {
          to: { type: 'string', description: 'Recipient phone number in E.164 format (+1234567890)' },
          body: { type: 'string', description: 'SMS message body' },
        },
        required: ['to', 'body'],
      },
    },
    {
      name: 'list_messages',
      description: 'List recent Twilio messages sent from this account',
      inputSchema: {
        type: 'object',
        properties: {
          limit: { type: 'number', description: 'Max messages to return (default 20)', default: 20 },
        },
      },
    },
    {
      name: 'get_account_info',
      description: 'Get Twilio account information and balance',
      inputSchema: { type: 'object', properties: {} },
    },
    {
      name: 'check_alpha_sender',
      description: 'Check if alphanumeric sender ID "LinkUp" is registered and active',
      inputSchema: { type: 'object', properties: {} },
    },
  ],
}));

server.setRequestHandler(CallToolRequestSchema, async (req) => {
  const { name, arguments: args } = req.params;

  try {
    switch (name) {
      case 'send_sms': {
        const { to, body } = args as { to: string; body: string };
        const from = process.env.TWILIO_ALPHA_SENDER ?? process.env.TWILIO_PHONE_NUMBER!;
        try {
          const msg = await client.messages.create({ from, to, body });
          return { content: [{ type: 'text', text: `Sent! SID: ${msg.sid}, Status: ${msg.status}` }] };
        } catch (err: unknown) {
          const twilioErr = err as { code?: number; message?: string };
          if (twilioErr.code === 21212 || twilioErr.code === 21601) {
            // Alpha sender not supported in this region — fall back to phone number
            const msg = await client.messages.create({ from: process.env.TWILIO_PHONE_NUMBER!, to, body });
            return { content: [{ type: 'text', text: `Sent via phone number (alpha sender not supported in this region). SID: ${msg.sid}` }] };
          }
          throw err;
        }
      }

      case 'list_messages': {
        const limit = (args as { limit?: number }).limit ?? 20;
        const messages = await client.messages.list({ limit });
        const summary = messages.map(m => ({
          sid: m.sid,
          to: m.to,
          from: m.from,
          body: m.body?.slice(0, 50),
          status: m.status,
          dateSent: m.dateSent,
        }));
        return { content: [{ type: 'text', text: JSON.stringify(summary, null, 2) }] };
      }

      case 'get_account_info': {
        const account = await client.api.accounts(process.env.TWILIO_ACCOUNT_SID!).fetch();
        const balance = await client.balance.fetch();
        return {
          content: [{
            type: 'text',
            text: JSON.stringify({
              friendlyName: account.friendlyName,
              status: account.status,
              balance: balance.balance,
              currency: balance.currency,
            }, null, 2),
          }],
        };
      }

      case 'check_alpha_sender': {
        try {
          const senders = await client.messaging.v1.services.list({ limit: 20 });
          return {
            content: [{
              type: 'text',
              text: `Messaging services: ${JSON.stringify(
                senders.map(s => ({ sid: s.sid, friendlyName: s.friendlyName })),
                null,
                2,
              )}`,
            }],
          };
        } catch {
          return { content: [{ type: 'text', text: 'Could not retrieve alpha sender info. Check Twilio console > Messaging > Sender Pool.' }] };
        }
      }

      default:
        return { content: [{ type: 'text', text: `Unknown tool: ${name}` }], isError: true };
    }
  } catch (err) {
    const message = err instanceof Error ? err.message : String(err);
    return { content: [{ type: 'text', text: `Error: ${message}` }], isError: true };
  }
});

async function main() {
  const transport = new StdioServerTransport();
  await server.connect(transport);
  console.error('[Twilio MCP] Server running');
}

main().catch(console.error);
