import { send, sendToUser, AuthenticatedWs } from '../server';
import { turnService } from '../../services/turn.service';

interface CallPayload {
  callId: string;
  recipientId?: string;
  offer?: unknown;
  answer?: unknown;
  candidate?: unknown;
  videoEnabled?: boolean;
}

export function registerCallHandlers(
  ws: AuthenticatedWs,
  type: string,
  payload: unknown,
): void {
  const p = payload as CallPayload;

  switch (type) {
    case 'call:initiate': {
      // Send ICE config to caller first
      const iceServers = turnService.getIceServers(ws.userId);
      send(ws, 'call:ice-config', { iceServers });
      // Notify recipient
      sendToUser(p.recipientId!, 'call:incoming', {
        callId: p.callId,
        callerId: ws.userId,
        offer: p.offer,
        videoEnabled: p.videoEnabled ?? false,
      });
      break;
    }
    case 'call:answer':
      sendToUser(p.recipientId!, 'call:answered', { callId: p.callId, answer: p.answer });
      break;
    case 'call:ice':
      sendToUser(p.recipientId!, 'call:ice', { callId: p.callId, candidate: p.candidate });
      break;
    case 'call:end':
      sendToUser(p.recipientId!, 'call:ended', { callId: p.callId });
      break;
  }
}
