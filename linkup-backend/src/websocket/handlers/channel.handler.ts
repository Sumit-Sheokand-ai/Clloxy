import { send, sendToUser, AuthenticatedWs, userSockets } from '../server';
import { query, execute } from '../../db/connection';
import { logger } from '../../config/logger';

export function registerChannelHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  // channel:post fan-out is handled server-side via HTTP route
  // This handler is reserved for future real-time channel interactions
  logger.debug({ type }, '[WS] channel event received (handled via HTTP)');
}

/**
 * Fan-out a channel post to all online followers.
 * Called by the HTTP route handler after inserting the post.
 */
export async function fanOutChannelPost(
  channelId: string,
  postId: string,
  ciphertext: string,
  senderId: string,
): Promise<void> {
  const followers = await query<{ user_id: string }>(
    `SELECT user_id FROM channel_followers WHERE channel_id = $1 AND user_id != $2`,
    [channelId, senderId],
  );

  const postPayload = { channelId, postId, ciphertext };
  for (const f of followers) {
    sendToUser(f.user_id, 'channel:post', postPayload);
  }
}
