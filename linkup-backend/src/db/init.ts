import { Pool } from 'pg';
import fs from 'fs';
import path from 'path';
import dotenv from 'dotenv';
dotenv.config();

async function main() {
  const pool = new Pool({
    connectionString: process.env.DATABASE_URL!,
    ssl: { rejectUnauthorized: false },
  });

  const sql = fs.readFileSync(path.join(__dirname, 'schema.sql'), 'utf-8');

  // Split on statement boundaries, skip empty
  const statements = sql
    .split(/;\s*\n/)
    .map((s) => s.trim())
    .filter((s) => s.length > 0);

  const client = await pool.connect();
  try {
    for (const stmt of statements) {
      try {
        await client.query(stmt);
        console.log(`OK: ${stmt.slice(0, 60).replace(/\n/g, ' ')}...`);
      } catch (err: any) {
        // 42P07 = relation already exists — skip
        if (err.code === '42P07' || err.code === '42710') {
          console.log(`Already exists: ${stmt.slice(0, 50).replace(/\n/g, ' ')}...`);
        } else {
          console.error(`Failed: ${stmt.slice(0, 60)}`);
          throw err;
        }
      }
    }
  } finally {
    client.release();
    await pool.end();
  }

  console.log('PostgreSQL schema initialized');
}

main().catch(console.error);
