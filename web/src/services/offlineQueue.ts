import { indexedDBService } from './indexedDB';
import { signalRService } from './signalr';
import { SendQueue, type QueuedMessage, type QueueEvent, type QueueStore } from './sendQueue';

// Items that IndexedDB refused (private mode, quota): kept for this page only.
const memory = new Map<string, QueuedMessage>();

const store: QueueStore = {
  async list() {
    const saved = await indexedDBService.getPendingMessages().catch((error) => {
      console.error('Cannot read the send queue:', error);
      return [] as QueuedMessage[];
    });
    return [...saved.filter((item) => !memory.has(item.id)), ...memory.values()];
  },
  async put(item) {
    try {
      await indexedDBService.putPendingMessage(item);
      memory.delete(item.id);
    } catch (error) {
      console.error('Cannot save the send queue; keeping the message in memory:', error);
      memory.set(item.id, item);
    }
  },
  async delete(id) {
    memory.delete(id);
    await indexedDBService.deletePendingMessage(id).catch((error) => {
      // The server recognizes the message if it is sent again.
      console.error('Cannot remove a message from the send queue:', error);
    });
  },
};

export const offlineQueueService = new SendQueue({
  store,
  isConnected: () => signalRService.isConnected(),
  withLock: async (work) => {
    // Web Locks need a secure context; without them the server still recognizes repeats.
    if (navigator.locks) await navigator.locks.request('send-queue', work);
    else await work();
  },
  send: (item) =>
    item.type === 'text'
      ? signalRService.sendMessage({
          conversationId: item.conversationId,
          content: item.content,
          type: 'text',
          replyToMessageId: item.replyToMessageId,
          mentions: item.mentions ?? [],
          tempId: item.id,
        })
      : signalRService.sendMediaMessage(
          item.conversationId,
          item.mediaUrl ?? '',
          item.mediaType ?? 'file',
          item.thumbnailUrl,
          item.metadata,
          item.replyToMessageId,
          item.id
        ),
});

// Tabs share the stored queue, so another tab can send a message written here.
if (typeof BroadcastChannel !== 'undefined') {
  const channel = new BroadcastChannel('send-queue');
  let relaying = false;
  channel.onmessage = (event: MessageEvent<QueueEvent>) => {
    relaying = true;
    offlineQueueService.notify(event.data);
    relaying = false;
    // Set the retry timer here too, in case that tab is closed.
    if (event.data.status === 'retrying') void offlineQueueService.flush();
  };
  offlineQueueService.subscribe((event) => {
    if (!relaying) channel.postMessage(event);
  });
}
