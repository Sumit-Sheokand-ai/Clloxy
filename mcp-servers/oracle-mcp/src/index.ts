import { Server } from '@modelcontextprotocol/sdk/server/index.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import {
  CallToolRequestSchema,
  ListToolsRequestSchema,
} from '@modelcontextprotocol/sdk/types.js';
import oracledb from 'oracledb';
import dotenv from 'dotenv';

dotenv.config({ path: '../../clloxy-backend/.env' });

oracledb.outFormat = oracledb.OUT_FORMAT_OBJECT;

let pool: oracledb.Pool | null = null;

async function getPool(): Promise<oracledb.Pool> {
  if (pool) return pool;
  if (process.env.ORACLE_WALLET_DIR) {
    oracledb.initOracleClient({ configDir: process.env.ORACLE_WALLET_DIR });
  }
  pool = await oracledb.createPool({
    user: process.env.ORACLE_USER!,
    password: process.env.ORACLE_PASSWORD!,
    connectString: process.env.ORACLE_CONNECTION_STRING!,
    poolMin: 1,
    poolMax: 5,
  });
  return pool;
}

async function runQuery(sql: string, binds: unknown[] = []): Promise<unknown> {
  const p = await getPool();
  const conn = await p.getConnection();
  try {
    const result = await conn.execute(sql, binds, { outFormat: oracledb.OUT_FORMAT_OBJECT });
    return {
      rows: result.rows ?? [],
      rowsAffected: result.rowsAffected ?? 0,
    };
  } finally {
    await conn.close();
  }
}

const server = new Server(
  { name: 'clloxy-oracle-mcp', version: '1.0.0' },
  { capabilities: { tools: {} } },
);

server.setRequestHandler(ListToolsRequestSchema, async () => ({
  tools: [
    {
      name: 'query',
      description: 'Run a SELECT SQL query against the Clloxy Oracle database',
      inputSchema: {
        type: 'object',
        properties: {
          sql: { type: 'string', description: 'SELECT SQL statement' },
          binds: { type: 'array', description: 'Bind parameters', items: {}, default: [] },
        },
        required: ['sql'],
      },
    },
    {
      name: 'execute',
      description: 'Run an INSERT/UPDATE/DELETE statement (use with care)',
      inputSchema: {
        type: 'object',
        properties: {
          sql: { type: 'string', description: 'DML SQL statement' },
          binds: { type: 'array', description: 'Bind parameters', items: {}, default: [] },
        },
        required: ['sql'],
      },
    },
    {
      name: 'describe_table',
      description: 'Describe the columns of a table',
      inputSchema: {
        type: 'object',
        properties: {
          table: { type: 'string', description: 'Table name (e.g. USERS, MESSAGES)' },
        },
        required: ['table'],
      },
    },
    {
      name: 'list_tables',
      description: 'List all tables in the Clloxy schema',
      inputSchema: { type: 'object', properties: {} },
    },
    {
      name: 'get_stats',
      description: 'Get row counts and basic stats for all Clloxy tables',
      inputSchema: { type: 'object', properties: {} },
    },
  ],
}));

server.setRequestHandler(CallToolRequestSchema, async (req) => {
  const { name, arguments: args } = req.params;

  try {
    switch (name) {
      case 'query': {
        const result = await runQuery(
          (args as { sql: string; binds?: unknown[] }).sql,
          (args as { binds?: unknown[] }).binds ?? [],
        );
        return { content: [{ type: 'text', text: JSON.stringify(result, null, 2) }] };
      }

      case 'execute': {
        // Block dangerous statements
        const sql = ((args as { sql: string }).sql ?? '').trim().toUpperCase();
        if (sql.startsWith('DROP') || sql.startsWith('TRUNCATE')) {
          return { content: [{ type: 'text', text: 'ERROR: DROP and TRUNCATE are blocked for safety' }], isError: true };
        }
        const result = await runQuery(
          (args as { sql: string; binds?: unknown[] }).sql,
          (args as { binds?: unknown[] }).binds ?? [],
        );
        return { content: [{ type: 'text', text: JSON.stringify(result, null, 2) }] };
      }

      case 'describe_table': {
        const table = ((args as { table: string }).table ?? '').toUpperCase();
        const result = await runQuery(
          `SELECT column_name, data_type, data_length, nullable, data_default
           FROM user_tab_columns WHERE table_name = :table ORDER BY column_id`,
          [table],
        );
        return { content: [{ type: 'text', text: JSON.stringify(result, null, 2) }] };
      }

      case 'list_tables': {
        const result = await runQuery(
          `SELECT table_name, num_rows FROM user_tables ORDER BY table_name`,
        );
        return { content: [{ type: 'text', text: JSON.stringify(result, null, 2) }] };
      }

      case 'get_stats': {
        const tables = ['USERS', 'REFRESH_TOKENS', 'OTP_CODES', 'DEVICES',
                        'ONE_TIME_PRE_KEYS', 'MESSAGES', 'GROUPS_TBL',
                        'GROUP_MEMBERS', 'MEDIA_ATTACHMENTS'];
        const stats: Record<string, number> = {};
        for (const t of tables) {
          const rows = await runQuery(`SELECT COUNT(*) AS cnt FROM ${t}`) as { rows: Array<{ CNT: number }> };
          stats[t] = rows.rows[0]?.CNT ?? 0;
        }
        return { content: [{ type: 'text', text: JSON.stringify(stats, null, 2) }] };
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
  console.error('[Oracle MCP] Server running');
}

main().catch(console.error);
