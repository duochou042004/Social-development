import type { MessageMetadata, SendAck } from '../types';

// Outgoing message queue (F-07, ADR-0003). Every send is stored here first and removed only when
// the server acknowledges that message, so a lost connection or acknowledgement can delay a
// message but not lose it. The server recognizes a repeated ID, so sending again is safe.
// No browser or SignalR access in this file: both are passed in, which keeps it testable in Node.

export const MAX_ATTEMPTS = 5;
const RETRY_BASE_MS = 1_000;
const RETRY_CAP_MS = 30_000;

export interface QueuedMessage {
  // Client message ID, sent as tempId and repeated on every attempt.
  id: string;
  // Missing on items stored before T3.5.
  userId?: string;
  conversationId: string;
  type: 'text' | 'media';
  content?: string;
  mentions?: string[];
  mediaType?: string;
  mediaUrl?: string;
  thumbnailUrl?: string;
  metadata?: MessageMetadata;
  replyToMessageId?: string;
  timestamp: number;
  retryCount: number;
  nextAttemptAt?: number;
  failed?: boolean;
}

export interface QueueStore {
  list(): Promise<QueuedMessage[]>;
  put(item: QueuedMessage): Promise<void>;
  delete(id: string): Promise<void>;
}

export type QueueStatus = 'pending' | 'sending' | 'retrying' | 'failed' | 'sent' | 'discarded';

export interface QueueEvent {
  id: string;
  userId: string;
  conversationId: string;
  status: QueueStatus;
  ack?: SendAck;
}

interface SendQueueDeps {
  store: QueueStore;
  send: (item: QueuedMessage) => Promise<SendAck | null | undefined>;
  isConnected: () => boolean;
  // One flush at a time across tabs: they share the store.
  withLock?: (work: () => Promise<void>) => Promise<void>;
  now?: () => number;
  random?: () => number;
}

// Exponential backoff with jitter between 50% and 100% of the step.
export function backoffDelay(attempt: number, random: () => number = Math.random): number {
  const step = Math.min(RETRY_CAP_MS, RETRY_BASE_MS * 2 ** attempt);
  return Math.round(step * (0.5 + random() / 2));
}

export function queueStatusOf(item: QueuedMessage): 'pending' | 'retrying' | 'failed' {
  if (item.failed) return 'failed';
  return item.retryCount > 0 ? 'retrying' : 'pending';
}

export class SendQueue {
  private readonly deps: SendQueueDeps;
  private readonly now: () => number;
  private readonly listeners = new Set<(event: QueueEvent) => void>();
  // Acknowledgements of this session, for views that loaded their data before the ack arrived.
  private readonly acks = new Map<string, SendAck>();
  private readonly discarded = new Set<string>();
  private userId: string | null = null;
  private running: Promise<void> | null = null;
  private runAgain = false;
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor(deps: SendQueueDeps) {
    this.deps = deps;
    this.now = deps.now ?? Date.now;
  }

  // Only this user's messages are sent; null (logged out) stops the queue but keeps its items.
  setUser(userId: string | null): void {
    this.userId = userId;
    if (userId) {
      void this.flush();
    } else {
      clearTimeout(this.timer);
    }
  }

  subscribe(listener: (event: QueueEvent) => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  // Also used for events of other tabs, which can send this tab's messages.
  notify(event: QueueEvent): void {
    if (event.ack) this.acks.set(event.id, event.ack);
    if (event.status === 'discarded') this.discarded.add(event.id);
    if (event.userId !== this.userId) return;
    this.listeners.forEach((listener) => listener(event));
  }

  ackOf(id: string): SendAck | undefined {
    return this.acks.get(id);
  }

  // Resolves when the message is stored, not when it is sent.
  async enqueue(message: Omit<QueuedMessage, 'userId' | 'timestamp' | 'retryCount'>): Promise<void> {
    if (!this.userId) throw new Error('Cannot queue a message without a signed-in user');
    const item: QueuedMessage = { ...message, userId: this.userId, timestamp: this.now(), retryCount: 0 };
    await this.deps.store.put(item);
    if (!this.deps.isConnected()) this.report(item, 'pending');
    void this.flush();
  }

  async pending(conversationId: string): Promise<QueuedMessage[]> {
    return (await this.items()).filter((item) => item.conversationId === conversationId);
  }

  async retry(id: string): Promise<void> {
    const item = (await this.items()).find((queued) => queued.id === id);
    if (!item) return;
    const fresh = { ...item, retryCount: 0, nextAttemptAt: undefined, failed: false };
    await this.deps.store.put(fresh);
    this.report(fresh, 'pending');
    void this.flush();
  }

  // True when the message was still queued.
  async discard(id: string): Promise<boolean> {
    const item = (await this.items()).find((queued) => queued.id === id);
    if (!item) return false;
    this.discarded.add(id);
    await this.deps.store.delete(id);
    this.report(item, 'discarded');
    return true;
  }

  flush(): Promise<void> {
    if (this.running) {
      this.runAgain = true;
      return this.running;
    }
    this.running = this.run().finally(() => {
      this.running = null;
    });
    return this.running;
  }

  private async run(): Promise<void> {
    const withLock = this.deps.withLock ?? ((work) => work());
    do {
      this.runAgain = false;
      try {
        if (this.canSend()) await withLock(() => this.sendDueItems());
      } catch (error) {
        console.error('Send queue stopped early:', error);
      }
    } while (this.runAgain);
  }

  private canSend(): boolean {
    return this.userId !== null && this.deps.isConnected();
  }

  private async sendDueItems(): Promise<void> {
    clearTimeout(this.timer);
    const userId = this.userId;
    const waiting = new Set<string>();
    let wakeAt = Infinity;

    for (const item of await this.items()) {
      // A message waiting for its retry holds back later ones, so a conversation keeps its order.
      if (item.failed || this.discarded.has(item.id) || waiting.has(item.conversationId)) continue;

      if ((item.nextAttemptAt ?? 0) <= this.now()) {
        if (this.userId !== userId || !this.canSend()) return;
        const updated = await this.attempt(item);
        if (!updated || updated.failed) continue;
        item.nextAttemptAt = updated.nextAttemptAt;
      }

      waiting.add(item.conversationId);
      wakeAt = Math.min(wakeAt, item.nextAttemptAt ?? this.now());
    }

    if (wakeAt !== Infinity && this.userId === userId) {
      this.timer = setTimeout(() => void this.flush(), Math.max(0, wakeAt - this.now()));
    }
  }

  // Returns the item as it stays in the queue, or null when it left the queue.
  private async attempt(item: QueuedMessage): Promise<QueuedMessage | null> {
    this.report(item, 'sending');
    let ack: SendAck | null | undefined;
    try {
      ack = await this.deps.send(item);
    } catch (error) {
      console.warn('Send attempt failed:', error);
    }

    const matches = ack?.clientMessageId === item.id;
    if (ack && matches && ack.status === 'sent') {
      this.report(item, 'sent', ack);
      await this.deps.store.delete(item.id);
      return null;
    }

    if (this.discarded.has(item.id)) return null;

    const retryCount = item.retryCount + 1;
    // Anything but server_error is a refusal that the same message would get again.
    const refused = ack != null && matches && ack.status === 'failed' && ack.error !== 'server_error';
    const updated: QueuedMessage = {
      ...item,
      retryCount,
      failed: refused || retryCount >= MAX_ATTEMPTS,
      nextAttemptAt: this.now() + backoffDelay(item.retryCount, this.deps.random),
    };
    await this.deps.store.put(updated);
    this.report(updated, queueStatusOf(updated));
    return updated;
  }

  // This user's items, oldest first. An item without a user ID (stored before T3.5) could belong to
  // anyone who used this browser, so it is shown as failed and sent only by an explicit retry.
  private async items(): Promise<QueuedMessage[]> {
    const userId = this.userId;
    if (!userId) return [];
    return (await this.deps.store.list())
      .filter((item) => !item.userId || item.userId === userId)
      .map((item) => (item.userId ? item : { ...item, userId, failed: true }))
      .sort((a, b) => a.timestamp - b.timestamp);
  }

  private report(item: QueuedMessage, status: QueueStatus, ack?: SendAck): void {
    this.notify({ id: item.id, userId: item.userId!, conversationId: item.conversationId, status, ack });
  }
}
