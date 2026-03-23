/**
 * Test app factory — creates an Express app instance without starting the HTTP server.
 * Import this instead of src/index.ts in tests.
 */
import express from 'express';
import authRoutes from '../../routes/auth.routes';
import messageRoutes from '../../routes/message.routes';
import groupRoutes from '../../routes/group.routes';
import channelRoutes from '../../routes/channel.routes';
import statusRoutes from '../../routes/status.routes';
import userRoutes from '../../routes/user.routes';
import deviceRoutes from '../../routes/device.routes';
import quickReplyRoutes from '../../routes/quickreply.routes';
import awayMessageRoutes from '../../routes/awaymessage.routes';
import chatFolderRoutes from '../../routes/chatfolder.routes';
import statusAudienceRoutes from '../../routes/statusaudience.routes';
import conversationRoutes from '../../routes/conversation.routes';

export function buildApp() {
  const app = express();
  app.use(express.json());

  app.use('/api/auth', authRoutes);
  app.use('/api/messages', messageRoutes);
  app.use('/api/groups', groupRoutes);
  app.use('/api/channels', channelRoutes);
  app.use('/api/status', statusRoutes);
  app.use('/api/users', userRoutes);
  app.use('/api/devices', deviceRoutes);
  app.use('/api/quick-replies', quickReplyRoutes);
  app.use('/api/away-message', awayMessageRoutes);
  app.use('/api/chat-folders', chatFolderRoutes);
  app.use('/api/status-audience', statusAudienceRoutes);
  app.use('/api/conversations', conversationRoutes);

  return app;
}
