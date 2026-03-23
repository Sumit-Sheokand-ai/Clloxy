/**
 * Group route tests — events, member tags, message queue, silent exit, voice chat.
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
  getRedis: () => ({ get: vi.fn(), set: vi.fn(), del: vi.fn() }),
}));
vi.mock('../websocket/server', () => ({ sendToUser: vi.fn() }));
vi.mock('../config/firebase', () => ({ getFirebaseApp: vi.fn() }));

describe('Group Events — unauthenticated', () => {
  it('POST /api/groups/:id/events returns 401', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/groups/grp-id/events').send({
      title: 'Team meetup', eventAt: new Date(Date.now() + 86400000).toISOString(),
    });
    expect(res.status).toBe(401);
  });

  it('GET /api/groups/:id/events returns 401', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/groups/grp-id/events');
    expect(res.status).toBe(401);
  });

  it('POST /api/groups/:id/events/:eventId/rsvp returns 401', async () => {
    const app = buildApp();
    const res = await request(app)
      .post('/api/groups/grp-id/events/evt-id/rsvp')
      .send({ response: 'GOING' });
    expect(res.status).toBe(401);
  });
});

describe('Group Member Tags — unauthenticated', () => {
  it('PUT /api/groups/:id/members/:userId/tag returns 401', async () => {
    const app = buildApp();
    const res = await request(app)
      .put('/api/groups/grp-id/members/usr-id/tag')
      .send({ tag: 'Project Lead' });
    expect(res.status).toBe(401);
  });
});

describe('Silent Group Exit — unauthenticated', () => {
  it('POST /api/groups/:id/leave-silent returns 401', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/groups/grp-id/leave-silent');
    expect(res.status).toBe(401);
  });
});

describe('Group Message Queue — unauthenticated', () => {
  it('GET /api/groups/:id/message-queue returns 401', async () => {
    const app = buildApp();
    const res = await request(app).get('/api/groups/grp-id/message-queue');
    expect(res.status).toBe(401);
  });
});

describe('Group Voice Chat — unauthenticated', () => {
  it('POST /api/groups/:id/voice-chat/start returns 401', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/groups/grp-id/voice-chat/start');
    expect(res.status).toBe(401);
  });
});

describe('Existing group routes — role validation', () => {
  it('PUT /api/groups/:id/permissions returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).put('/api/groups/grp-id/permissions').send({
      sendMessagesRestriction: 'ADMINS_ONLY',
    });
    expect(res.status).toBe(401);
  });

  it('POST /api/groups returns 401 without auth', async () => {
    const app = buildApp();
    const res = await request(app).post('/api/groups').send({
      name: 'Test Group', memberUserIds: [],
    });
    expect(res.status).toBe(401);
  });
});
