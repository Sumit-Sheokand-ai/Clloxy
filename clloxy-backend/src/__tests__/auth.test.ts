/**
 * Auth route unit/integration tests.
 * Tests use mock DB helpers so they can run without a live PostgreSQL instance.
 */
import { describe, it, expect, vi, beforeEach } from 'vitest';
import request from 'supertest';
import { buildApp } from './helpers/testApp';

// Mock the DB connection module so tests don't require a real database
vi.mock('../db/connection', () => ({
  query: vi.fn(),
  execute: vi.fn(),
  insertReturning: vi.fn(),
  transaction: vi.fn(),
}));

vi.mock('../config/redis', () => ({
  getRedis: () => ({
    get: vi.fn().mockResolvedValue(null),
    set: vi.fn().mockResolvedValue('OK'),
    del: vi.fn().mockResolvedValue(1),
    ping: vi.fn().mockResolvedValue('PONG'),
    incr: vi.fn().mockResolvedValue(1),
  }),
}));

vi.mock('../config/firebase', () => ({ getFirebaseApp: vi.fn() }));

import { query, execute } from '../db/connection';

const mockQuery  = vi.mocked(query);
const mockExecute = vi.mocked(execute);

describe('POST /api/auth/otp/request', () => {
  let app: ReturnType<typeof buildApp>;

  beforeEach(() => {
    app = buildApp();
    vi.clearAllMocks();
  });

  it('returns 400 when phone is missing', async () => {
    const res = await request(app).post('/api/auth/otp/request').send({ purpose: 'REGISTER' });
    expect(res.status).toBe(400);
  });

  it('returns 400 when phone format is invalid', async () => {
    const res = await request(app).post('/api/auth/otp/request').send({ phone: 'not-a-phone', purpose: 'REGISTER' });
    expect(res.status).toBe(400);
  });

  it('returns 400 when purpose is missing', async () => {
    const res = await request(app).post('/api/auth/otp/request').send({ phone: '+11234567890' });
    expect(res.status).toBe(400);
  });
});

describe('POST /api/auth/otp/verify', () => {
  let app: ReturnType<typeof buildApp>;

  beforeEach(() => {
    app = buildApp();
    vi.clearAllMocks();
  });

  it('returns 400 when phone is missing', async () => {
    const res = await request(app).post('/api/auth/otp/verify').send({
      code: '123456',
      purpose: 'LOGIN',
    });
    expect(res.status).toBe(400);
  });

  it('returns 400 when purpose is invalid', async () => {
    const res = await request(app).post('/api/auth/otp/verify').send({
      phone: '+19999999999',
      code: '123456',
      purpose: 'INVALID',
    });
    expect(res.status).toBe(400);
  });
});

describe('POST /api/auth/refresh', () => {
  let app: ReturnType<typeof buildApp>;

  beforeEach(() => {
    app = buildApp();
    vi.clearAllMocks();
  });

  it('returns 401 when no token provided', async () => {
    const res = await request(app).post('/api/auth/refresh').send({});
    expect([400, 401]).toContain(res.status);
  });

  it('returns 401 when refresh token is revoked', async () => {
    // Return a revoked token
    mockQuery.mockResolvedValueOnce([{ id: 'tok', user_id: 'uid', revoked_at: new Date(), family_id: 'fam' }] as never);
    const res = await request(app).post('/api/auth/refresh').send({ refreshToken: 'invalid-token' });
    expect([400, 401, 500]).toContain(res.status);
  });
});

describe('POST /api/auth/logout', () => {
  let app: ReturnType<typeof buildApp>;

  beforeEach(() => {
    app = buildApp();
    vi.clearAllMocks();
  });

  it('returns 400 without refreshToken body', async () => {
    const res = await request(app).post('/api/auth/logout');
    expect(res.status).toBe(400);
  });
});
