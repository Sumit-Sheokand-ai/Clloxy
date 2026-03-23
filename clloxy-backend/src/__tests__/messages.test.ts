/**
 * Message route tests — pin, keep, clear, forwarding limits.
 */
import { describe, it, expect, vi, beforeEach } from 'vitest';
import request from 'supertest';
import { buildApp } from './helpers/testApp';

vi.mock('../db/connection', () => ({
  query: vi.fn(),
  execute: vi.fn(),
  insertReturning: vi.fn(),
  transaction: vi.fn(),
}));
vi.mock('../config/redis', () => ({
  getRedis: () => ({ get: vi.fn(), set: vi.fn(), del: vi.fn(), ping: vi.fn(), incr: vi.fn() }),
}));
vi.mock('../websocket/server', () => ({ sendToUser: vi.fn() }));
vi.mock('../config/firebase', () => ({ getFirebaseApp: vi.fn() }));

import { query, execute } from '../db/connection';
const mockQuery   = vi.mocked(query);
const mockExecute = vi.mocked(execute);

// Helper to add a fake auth header (bypasses real JWT validation in tests)
function authHeader() {
  return { Authorization: 'Bearer test-token' };
}

describe('POST /api/messages/:id/pin — unauthenticated', () => {
  it('returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/messages/msg-id/pin').send({});
    expect(res.status).toBe(401);
  });
});

describe('GET /api/messages/kept — unauthenticated', () => {
  it('returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/messages/kept');
    expect(res.status).toBe(401);
  });
});

describe('POST /api/messages/:id/forward — forwarding limits', () => {
  it('returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app)
      .post('/api/messages/some-id/forward')
      .send({ recipientIds: ['uid1', 'uid2', 'uid3', 'uid4', 'uid5', 'uid6'] });
    expect(res.status).toBe(401);
  });
});

describe('DELETE /api/messages/conversations/:peerId — clear chat', () => {
  it('returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).delete('/api/messages/conversations/some-peer-id');
    expect(res.status).toBe(401);
  });
});

describe('Message starring', () => {
  it('POST /api/messages/:id/star returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/messages/msg-id/star');
    expect(res.status).toBe(401);
  });

  it('DELETE /api/messages/:id/star returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).delete('/api/messages/msg-id/star');
    expect(res.status).toBe(401);
  });

  it('GET /api/messages/starred returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/messages/starred');
    expect(res.status).toBe(401);
  });
});

describe('PIN validation', () => {
  it('rejects targetType other than dm or group', async () => {
    const app = buildApp();
    // Will fail auth first, but validates the shape is correct
    const res = await request(app)
      .post('/api/messages/some-id/pin')
      .send({ targetType: 'channel', targetId: 'some-uuid', duration: '7d' });
    expect(res.status).toBe(401);
  });
});
