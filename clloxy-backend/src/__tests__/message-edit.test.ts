import { describe, it, expect } from 'vitest';
import { canEditMessage } from '../websocket/handlers/message-edit.util';

describe('canEditMessage', () => {
  it('allows edit within 15 minutes', () => {
    const sentAt = new Date(Date.now() - 5 * 60 * 1000);
    expect(canEditMessage(sentAt)).toBe(true);
  });

  it('rejects edit after 15 minutes', () => {
    const sentAt = new Date(Date.now() - 16 * 60 * 1000);
    expect(canEditMessage(sentAt)).toBe(false);
  });

  it('allows edit at exactly 15 minutes', () => {
    const sentAt = new Date(Date.now() - 15 * 60 * 1000 + 100);
    expect(canEditMessage(sentAt)).toBe(true);
  });
});
