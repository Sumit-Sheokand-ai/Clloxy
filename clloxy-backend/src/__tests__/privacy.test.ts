/**
 * Privacy endpoint tests — strict settings, block unknown messages,
 * advanced chat privacy, quick replies, away messages.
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

describe('GET /api/users/me/privacy — unauthenticated', () => {
  it('returns 401', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/users/me/privacy');
    expect(res.status).toBe(401);
  });
});

describe('PUT /api/users/me/privacy — unauthenticated', () => {
  it('returns 401', async () => {
    const app = buildApp();
    const res = await request(app).put('/api/users/me/privacy').send({ readReceiptsEnabled: false });
    expect(res.status).toBe(401);
  });
});

describe('POST /api/users/me/privacy/strict — unauthenticated', () => {
  it('returns 401', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/users/me/privacy/strict');
    expect(res.status).toBe(401);
  });
});

describe('Quick Replies CRUD', () => {
  it('GET /api/quick-replies returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/quick-replies');
    expect(res.status).toBe(401);
  });

  it('POST /api/quick-replies returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app)
      .post('/api/quick-replies')
      .send({ shortcut: '/thanks', message: 'Thank you!' });
    expect(res.status).toBe(401);
  });
});

describe('Away Messages', () => {
  it('GET /api/away-message returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/away-message');
    expect(res.status).toBe(401);
  });

  it('PUT /api/away-message with invalid schedule returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app)
      .put('/api/away-message')
      .send({ isEnabled: true, message: 'Out of office', schedule: { from: '09:00', to: '18:00', days: [1, 2, 3, 4, 5] } });
    expect(res.status).toBe(401);
  });
});

describe('Chat Folders', () => {
  it('GET /api/chat-folders returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/chat-folders');
    expect(res.status).toBe(401);
  });

  it('POST /api/chat-folders returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/chat-folders').send({ name: 'Work', filterType: 'CUSTOM' });
    expect(res.status).toBe(401);
  });
});

describe('Status Audience', () => {
  it('GET /api/status-audience returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/status-audience');
    expect(res.status).toBe(401);
  });
});
