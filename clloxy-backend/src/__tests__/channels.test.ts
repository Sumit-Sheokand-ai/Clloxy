/**
 * Channel route tests — pin, star, report, retention.
 */
import { describe, it, expect, vi } from 'vitest';
import request from 'supertest';
import { buildApp } from './helpers/testApp';

vi.mock('../db/connection', () => ({
  query: vi.fn(),
  execute: vi.fn(),
  insertReturning: vi.fn(),
  transaction: vi.fn(),
}));
vi.mock('../config/redis', () => ({
  getRedis: () => ({ get: vi.fn(), set: vi.fn(), del: vi.fn() }),
}));
vi.mock('../websocket/server', () => ({ sendToUser: vi.fn() }));
vi.mock('../config/firebase', () => ({ getFirebaseApp: vi.fn() }));

describe('Channel Pin Post', () => {
  it('POST /api/channels/:id/posts/:postId/pin returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/channels/ch-id/posts/post-id/pin');
    expect(res.status).toBe(401);
  });
});

describe('Channel Star Post', () => {
  it('POST /api/channels/:id/posts/:postId/star returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/channels/ch-id/posts/post-id/star');
    expect(res.status).toBe(401);
  });

  it('DELETE /api/channels/:id/posts/:postId/star returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).delete('/api/channels/ch-id/posts/post-id/star');
    expect(res.status).toBe(401);
  });
});

describe('Channel Report', () => {
  it('POST /api/channels/:id/report returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app)
      .post('/api/channels/ch-id/report')
      .send({ reason: 'Spam content' });
    expect(res.status).toBe(401);
  });
});

describe('Channel Update (retention)', () => {
  it('PUT /api/channels/:id returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).put('/api/channels/ch-id').send({ retentionDays: 7 });
    expect(res.status).toBe(401);
  });
});

describe('Status Question Sticker', () => {
  it('POST /api/status/:id/answer returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app)
      .post('/api/status/status-id/answer')
      .send({ answer: 'My answer' });
    expect(res.status).toBe(401);
  });

  it('GET /api/status/:id/answers returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/status/status-id/answers');
    expect(res.status).toBe(401);
  });
});
