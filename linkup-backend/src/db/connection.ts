import { Pool, PoolClient, QueryResultRow } from 'pg';
import { env } from '../config/env';
import { logger } from '../config/logger';

export type { PoolClient };

let pool: Pool | null = null;

export async function initPool(): Promise<void> {
  const sslConfig = env.DB_SSL_CA
    ? { rejectUnauthorized: true, ca: env.DB_SSL_CA }
    : { rejectUnauthorized: false }; // fallback for dev; connection is still TLS-encrypted

  pool = new Pool({
    connectionString: env.DATABASE_URL,
    ssl: sslConfig,
    max: 20,
    idleTimeoutMillis: 30_000,
    connectionTimeoutMillis: 5_000,
  });

  // Verify connection on startup
  const client = await pool.connect();
  client.release();
  logger.info('[DB] PostgreSQL connection pool initialized');
}

export async function closePool(): Promise<void> {
  if (pool) {
    await pool.end();
    pool = null;
  }
}

/**
 * Run a SELECT query and return typed rows (columns are lowercase).
 */
export async function query<T extends QueryResultRow = Record<string, unknown>>(
  sql: string,
  params: unknown[] = [],
): Promise<T[]> {
  if (!pool) throw new Error('DB pool not initialized');
  const result = await pool.query<T>(sql, params);
  return result.rows;
}

/**
 * Execute a DML statement (INSERT/UPDATE/DELETE) and return rowsAffected.
 */
export async function execute(
  sql: string,
  params: unknown[] = [],
): Promise<number> {
  if (!pool) throw new Error('DB pool not initialized');
  const result = await pool.query(sql, params);
  return result.rowCount ?? 0;
}

/**
 * Execute an INSERT...RETURNING id statement and return the generated UUID.
 */
export async function insertReturning(
  sql: string,
  params: unknown[] = [],
): Promise<string> {
  if (!pool) throw new Error('DB pool not initialized');
  const result = await pool.query<{ id: string }>(sql, params);
  return result.rows[0].id;
}

/**
 * Run multiple statements in a single transaction.
 */
export async function transaction(
  fn: (client: PoolClient) => Promise<void>,
): Promise<void> {
  if (!pool) throw new Error('DB pool not initialized');
  const client = await pool.connect();
  try {
    await client.query('BEGIN');
    await fn(client);
    await client.query('COMMIT');
  } catch (err) {
    await client.query('ROLLBACK');
    throw err;
  } finally {
    client.release();
  }
}
