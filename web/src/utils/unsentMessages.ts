import type { Message, SendAck } from '../types';
import type { QueuedMessage } from '../services/sendQueue';

// Pure helpers that match a local, not yet confirmed message with its stored version (F-07).

const UNSENT = new Set<Message['status']>(['pending', 'sending', 'retrying', 'failed']);

export function isUnsent(message: Message): boolean {
  return UNSENT.has(message.status);
}

export function newClientMessageId(): string {
  // randomUUID needs a secure context; a LAN address over HTTP is not one.
  return crypto.randomUUID?.() ?? `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}-${Math.random().toString(36).slice(2)}`;
}

// Removes or replaces the local copy of a stored message. Returns the list and whether the stored
// message is now in it.
export function confirmMessage(messages: Message[], stored: Message): { messages: Message[]; found: boolean } {
  const isLocalCopy = (m: Message) =>
    !!stored.tempId && m.tempId === stored.tempId && m.senderId === stored.senderId && m.id !== stored.id && isUnsent(m);

  if (messages.some((m) => m.id === stored.id)) {
    return { messages: messages.some(isLocalCopy) ? messages.filter((m) => !isLocalCopy(m)) : messages, found: true };
  }
  if (messages.some(isLocalCopy)) {
    return { messages: messages.map((m) => (isLocalCopy(m) ? stored : m)), found: true };
  }
  return { messages, found: false };
}

// The acknowledgement can be the only confirmation the sender gets, when MessageSent was lost.
export function applyAck(messages: Message[], ack: SendAck): Message[] {
  const local = messages.find((m) => m.tempId === ack.clientMessageId && isUnsent(m));
  if (!local || !ack.messageId) return messages;
  return confirmMessage(messages, {
    ...local,
    id: ack.messageId,
    status: 'sent',
    createdAt: ack.createdAt ?? local.createdAt,
  }).messages;
}

export function toLocalMessage(item: QueuedMessage, status: Message['status']): Message {
  return {
    id: item.id,
    tempId: item.id,
    conversationId: item.conversationId,
    senderId: item.userId ?? '',
    content: item.content,
    mentions: item.mentions,
    type: (item.type === 'text' ? 'text' : item.mediaType ?? 'file') as Message['type'],
    mediaUrl: item.mediaUrl,
    thumbnailUrl: item.thumbnailUrl,
    metadata: item.metadata,
    replyToMessageId: item.replyToMessageId,
    status,
    createdAt: new Date(item.timestamp).toISOString(),
    reactions: [],
    isEdited: false,
    isForwarded: false,
    isDeletedForEveryone: false,
  };
}

// Adds local messages to a page loaded from the server, except those the server already has.
export function withUnsent(loaded: Message[], local: Message[]): Message[] {
  const stored = new Set(loaded.map((m) => m.tempId).filter(Boolean));
  const missing = local.filter((m) => !stored.has(m.tempId));
  return missing.length === 0 ? loaded : [...loaded, ...missing];
}
