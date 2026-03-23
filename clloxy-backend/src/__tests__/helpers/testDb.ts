/**
 * Test database helper — wraps each test in a transaction that is rolled back
 * after completion so tests do not leave state in the database.
 *
 * Usage:
 *   import { withTestDb } from './helpers/testDb';
 *
 *   beforeEach(async () => { db = await withTestDb.begin(); });
 *   afterEach(async () => { await withTestDb.rollback(); });
 */
import { Pool, PoolClient } from 'pg';

let pool: Pool | null = null;
let client: PoolClient | null = null;

function getPool(): Pool {
  if (!pool) {
    pool = new Pool({
      connectionString: process.env['DATABASE_URL'] ?? 'postgresql://postgres:test@localhost:5432/clloxy_test',
      max: 1,
    });
  }
  return pool;
}

export const withTestDb = {
  async begin(): Promise<PoolClient> {
    client = await getPool().connect();
    await client.query('BEGIN');
    return client;
  },

  async rollback(): Promise<void> {
    if (client) {
      try { await client.query('ROLLBACK'); } finally { client.release(); client = null; }
    }
  },

  async closePool(): Promise<void> {
    await withTestDb.rollback();
    if (pool) { await pool.end(); pool = null; }
  },
};
