# LinkUp MCP Servers

Custom Model Context Protocol (MCP) servers that extend Claude Code with direct access to the LinkUp infrastructure — Oracle Database and Twilio SMS.

---

## Directory Structure

```
mcp-servers/
├── oracle-mcp/          # Oracle DB MCP server
│   ├── src/index.ts
│   ├── package.json
│   └── tsconfig.json
├── twilio-mcp/          # Twilio SMS MCP server
│   ├── src/index.ts
│   ├── package.json
│   └── tsconfig.json
├── claude-mcp-config.json   # Claude Code settings snippet
└── README.md
```

---

## 1. Oracle DB MCP Server (`oracle-mcp/`)

Gives Claude Code read/write access to the LinkUp Oracle database. Useful for:
- Inspecting live data during development and debugging
- Running ad-hoc queries without opening a separate SQL client
- Checking row counts and schema structure instantly

### Tools exposed

| Tool | Description |
|------|-------------|
| `query` | Run a SELECT statement with optional bind parameters |
| `execute` | Run INSERT / UPDATE / DELETE (DROP and TRUNCATE are blocked) |
| `describe_table` | Show all columns, types, and nullability for a table |
| `list_tables` | List every table in the schema with approximate row counts |
| `get_stats` | Row counts for all core LinkUp tables in one call |

### Environment variables required

| Variable | Example | Notes |
|----------|---------|-------|
| `ORACLE_USER` | `LINKUP_USER` | DB username |
| `ORACLE_PASSWORD` | `secret` | DB password |
| `ORACLE_CONNECTION_STRING` | `(DESCRIPTION=...)` or Easy Connect string | From Oracle Cloud wallet / tnsnames.ora |
| `ORACLE_WALLET_DIR` | `/path/to/wallet` | Optional — only needed for mTLS / Autonomous DB wallets |

The server loads `.env` from `../../linkup-backend/.env` relative to the build output. You can override any variable in `claude-mcp-config.json` under the `env` key (values there take precedence).

---

## 2. Twilio MCP Server (`twilio-mcp/`)

Gives Claude Code the ability to inspect and send SMS through the LinkUp Twilio account. Useful for:
- Sending a test OTP to verify the flow end-to-end
- Auditing recent outbound messages
- Checking account balance before a demo

### Tools exposed

| Tool | Description |
|------|-------------|
| `send_sms` | Send an SMS to a number. Tries alphanumeric sender first, falls back to E.164 phone number |
| `list_messages` | List the N most recent messages sent from the account |
| `get_account_info` | Fetch account name, status, and current balance |
| `check_alpha_sender` | List Twilio Messaging Services to verify the "LinkUp" alpha sender is registered |

### Environment variables required

| Variable | Example | Notes |
|----------|---------|-------|
| `TWILIO_ACCOUNT_SID` | `ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx` | From Twilio console |
| `TWILIO_AUTH_TOKEN` | `...` | From Twilio console |
| `TWILIO_PHONE_NUMBER` | `+12025551234` | Purchased Twilio number — fallback sender |
| `TWILIO_ALPHA_SENDER` | `LinkUp` | Alphanumeric sender ID — see limitations below |

### Alphanumeric sender ID limitations by country

Alphanumeric sender IDs (like "LinkUp") are **not supported in all countries**. The `send_sms` tool automatically falls back to the phone number when Twilio returns error code 21212 or 21601.

Key limitations:

| Country | Alpha Sender Support |
|---------|---------------------|
| USA | Not supported — US numbers or short codes only |
| Canada | Not supported |
| Australia | Supported (pre-registration required) |
| UK | Supported |
| India | Supported (DLT registration required) |
| Germany | Supported |
| France | Supported |
| UAE | Supported (registration required) |
| Most of EU | Supported |

Always verify current support at: https://help.twilio.com/articles/223133767-International-support-for-Alphanumeric-Sender-ID

**To register an alpha sender:** Twilio Console > Messaging > Sender Pool > Add Alpha Sender.

---

## Building the Servers

Run these commands once before using MCP. Each server compiles TypeScript to `dist/`.

```bash
# Oracle MCP
cd D:/sumit14/sem_4/my_apps/mcp-servers/oracle-mcp
npm install
npm run build

# Twilio MCP
cd D:/sumit14/sem_4/my_apps/mcp-servers/twilio-mcp
npm install
npm run build
```

After building, `dist/index.js` is the entry point that Claude Code will invoke.

---

## Adding to Claude Code

### Option A — Project-level config (recommended)

Create or edit `.claude/settings.json` at the root of the LinkUp project (`D:/sumit14/sem_4/my_apps/LinkUp/.claude/settings.json`) and merge in the `mcpServers` block from `claude-mcp-config.json`:

```jsonc
{
  "mcpServers": {
    "linkup-oracle": {
      "command": "node",
      "args": ["D:/sumit14/sem_4/my_apps/mcp-servers/oracle-mcp/dist/index.js"],
      "env": {
        "ORACLE_USER": "LINKUP_USER",
        "ORACLE_PASSWORD": "<real password>",
        "ORACLE_CONNECTION_STRING": "<real connection string>",
        "ORACLE_WALLET_DIR": ""
      }
    },
    "linkup-twilio": {
      "command": "node",
      "args": ["D:/sumit14/sem_4/my_apps/mcp-servers/twilio-mcp/dist/index.js"],
      "env": {
        "TWILIO_ACCOUNT_SID": "<real SID>",
        "TWILIO_AUTH_TOKEN": "<real token>",
        "TWILIO_PHONE_NUMBER": "+1234567890",
        "TWILIO_ALPHA_SENDER": "LinkUp"
      }
    }
  }
}
```

Fill in the real values. The `env` block overrides whatever is in `linkup-backend/.env` for these MCP processes.

### Option B — Global config

Copy the same `mcpServers` block into `~/.claude/settings.json` if you want the servers available in all Claude Code projects.

### Verifying the config loaded

After restarting Claude Code, open a conversation and ask:

> "List your available MCP tools"

You should see `linkup-oracle` and `linkup-twilio` tools listed.

---

## Verifying the Oracle MCP Works

Once the server is running in Claude Code, ask:

> "Use the linkup-oracle MCP to list all tables in the schema"

Expected: a JSON array of table names. Then try:

> "Get stats for all LinkUp tables"

Expected: a JSON object with row counts for `USERS`, `MESSAGES`, `OTP_CODES`, etc.

If you get a connection error:
1. Confirm `ORACLE_USER`, `ORACLE_PASSWORD`, and `ORACLE_CONNECTION_STRING` are set correctly in `claude-mcp-config.json`.
2. If using Oracle Autonomous DB, set `ORACLE_WALLET_DIR` to the folder containing `tnsnames.ora` and `cwallet.sso`.
3. Make sure Oracle Instant Client is installed and on the system PATH (required by the `oracledb` npm package on Windows).

---

## Cloudflare MCP (bonus)

`claude-mcp-config.json` also includes an entry for the official Cloudflare MCP server. To enable it:

```bash
npm install -g wrangler
wrangler login
```

Then add the `cloudflare` entry from `claude-mcp-config.json` to your Claude Code settings. This gives Claude Code access to Cloudflare Workers, KV, R2, and DNS management for the LinkUp deployment.
