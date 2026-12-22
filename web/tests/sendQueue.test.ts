import assert from 'node:assert/strict';
import { test, type TestContext } from 'node:test';
import { MAX_ATTEMPTS, SendQueue, backoffDelay, type QueuedMessage, type QueueEvent } from '../src/services/sendQueue.ts';
import type { SendAck } from '../src/types/index.ts';

// F-07 / T3.5: messages wait for a connection, leave the queue only on their own acknowledgement,
// and end in a visible failed state that can be retried by hand.

const sentAck = (id: string): SendAck => ({
  clientMessageId: id, messageId: `stored-${id}`, status: 'sent', createdAt: '2026-12-22T00:00:00Z', error: null,
});
const failedAck = (id: string, error: string): SendAck => ({
  clientMessageId: id, messageId: null, status: 'failed', createdAt: null, error,
});

function setup(t: TestContext) {
  t.mock.timers.enable({ apis: ['setTimeout', 'Date'], now: 1_000_000 });
  t.mock.method(console, 'warn', () => undefined);
  const items = new Map<string, QueuedMessage>();
  const attempts: string[] = [];
  const events: QueueEvent[] = [];
  const world = {
    items,
    attempts,
    events,
    connected: true,
    respond: async (item: QueuedMessage): Promise<SendAck | null | undefined> => sentAck(item.id),
    queue: null as unknown as SendQueue,
    async settle() {
      // Queue work is promise chains only, so a few macrotasks let it finish.
      for (let i = 0; i < 5; i++) await new Promise((resolve) => setImmediate(resolve));
    },
    async advance(ms: number) {
      t.mock.timers.tick(ms);
      await world.settle();
    },
    async write(id: string, conversationId = 'conv-1') {
      await world.queue.enqueue({ id, conversationId, type: 'text', content: id, mentions: ['carol'] });
      await world.settle();
    },
    statuses: (id: string) => events.filter((event) => event.id === id).map((event) => event.status),
  };
  world.queue = new SendQueue({
    store: {
      list: async () => [...items.values()].map((item) => ({ ...item })),
      put: async (item) => void items.set(item.id, { ...item }),
      delete: async (id) => void items.delete(id),
    },
    isConnected: () => world.connected,
    send: (item) => {
      attempts.push(item.id);
      return world.respond(item);
    },
    random: () => 1,
  });
  world.queue.subscribe((event) => events.push(event));
  world.queue.setUser('alice');
  return world;
}

test('a message written while the hub is disconnected is queued and sent once it is connected', async (t) => {
  const w = setup(t);
  w.connected = false;

  await w.write('m1');

  assert.deepEqual(w.attempts, []);
  assert.deepEqual(w.statuses('m1'), ['pending']);
  const stored = w.items.get('m1');
  assert.equal(stored?.userId, 'alice');
  assert.deepEqual(stored?.mentions, ['carol']);

  w.connected = true;
  await w.queue.flush();

  assert.deepEqual(w.attempts, ['m1']);
  assert.equal(w.items.size, 0);
  assert.equal(w.queue.ackOf('m1')?.messageId, 'stored-m1');
});

test('a message is removed only after the acknowledgement, not when it is handed over', async (t) => {
  const w = setup(t);
  let acknowledge: (ack: SendAck) => void = () => undefined;
  w.respond = () => new Promise((resolve) => { acknowledge = resolve; });

  await w.write('m1');
  assert.deepEqual(w.attempts, ['m1']);
  assert.equal(w.items.has('m1'), true);

  acknowledge(sentAck('m1'));
  await w.settle();
  assert.equal(w.items.has('m1'), false);
});

test('a lost, missing or foreign acknowledgement keeps the message and repeats the same ID', async (t) => {
  const w = setup(t);
  const replies = [
    async () => { throw new Error('connection closed'); },
    async () => undefined,
    async () => sentAck('another-message'),
    async () => sentAck('m1'),
  ];
  w.respond = () => replies.shift()!();

  await w.write('m1');
  for (const remaining of [2, 1, 0]) {
    assert.equal(w.items.has('m1'), true);
    await w.advance(30_000);
    assert.equal(replies.length, remaining);
  }

  assert.deepEqual(w.attempts, ['m1', 'm1', 'm1', 'm1']);
  assert.equal(w.items.size, 0);
});

test('bounded retries end in a failed state that survives and can be retried by hand', async (t) => {
  const w = setup(t);
  w.respond = async (item) => failedAck(item.id, 'server_error');

  await w.write('m1');
  for (let i = 0; i < 10; i++) await w.advance(60_000);

  assert.equal(w.attempts.length, MAX_ATTEMPTS);
  assert.equal(w.statuses('m1').at(-1), 'failed');
  assert.equal(w.items.get('m1')?.failed, true);

  w.respond = async (item) => sentAck(item.id);
  await w.queue.retry('m1');
  await w.settle();

  assert.equal(w.statuses('m1').at(-1), 'sent');
  assert.equal(w.items.size, 0);
});

test('a refusal fails at once and does not hold back later messages', async (t) => {
  const w = setup(t);
  w.respond = async (item) => (item.id === 'bad' ? failedAck('bad', 'forbidden') : sentAck(item.id));

  await w.write('bad');
  await w.write('good');

  assert.deepEqual(w.attempts, ['bad', 'good']);
  assert.deepEqual([...w.items.keys()], ['bad']);
});

test('a message waiting for its retry holds back its own conversation only', async (t) => {
  const w = setup(t);
  let broken = true;
  w.respond = async (item) => (broken && item.id === 'a1' ? failedAck('a1', 'server_error') : sentAck(item.id));

  await w.write('a1', 'conv-a');
  await w.advance(1);
  await w.write('a2', 'conv-a');
  await w.write('b1', 'conv-b');
  assert.deepEqual(w.attempts, ['a1', 'b1']);

  broken = false;
  await w.advance(1_000);
  assert.deepEqual(w.attempts, ['a1', 'b1', 'a1', 'a2']);
});

test('a queue belongs to the user who wrote it', async (t) => {
  const w = setup(t);
  w.connected = false;
  await w.write('m1');

  w.queue.setUser('bob');
  w.connected = true;
  await w.queue.flush();
  assert.deepEqual(w.attempts, []);
  assert.deepEqual(await w.queue.pending('conv-1'), []);

  w.queue.setUser('alice');
  await w.settle();
  assert.deepEqual(w.attempts, ['m1']);
});

test('an item from before T3.5 has no user ID and is sent only by an explicit retry', async (t) => {
  const w = setup(t);
  w.items.set('old', { id: 'old', conversationId: 'conv-1', type: 'text', content: 'x', timestamp: 1, retryCount: 0 });

  await w.queue.flush();
  assert.deepEqual(w.attempts, []);
  assert.equal((await w.queue.pending('conv-1'))[0].failed, true);

  await w.queue.retry('old');
  await w.settle();
  assert.deepEqual(w.attempts, ['old']);
});

test('a discarded message is not sent', async (t) => {
  const w = setup(t);
  w.connected = false;
  await w.write('m1');

  assert.equal(await w.queue.discard('m1'), true);
  assert.equal(await w.queue.discard('m1'), false);
  w.connected = true;
  await w.queue.flush();

  assert.deepEqual(w.attempts, []);
  assert.equal(w.statuses('m1').at(-1), 'discarded');
});

test('a message discarded in another tab is not put back by a send in progress', async (t) => {
  const w = setup(t);
  let lose: () => void = () => undefined;
  w.respond = () => new Promise((_, reject) => { lose = () => reject(new Error('connection closed')); });
  await w.write('m1');
  await w.write('m2');

  for (const id of ['m1', 'm2']) {
    w.items.delete(id);
    w.queue.notify({ id, userId: 'alice', conversationId: 'conv-1', status: 'discarded' });
  }
  lose();
  await w.settle();
  await w.advance(60_000);

  assert.deepEqual(w.attempts, ['m1']);
  assert.equal(w.items.size, 0);
});

test('backoff doubles, is capped and has jitter', () => {
  assert.deepEqual([0, 1, 2, 10].map((n) => backoffDelay(n, () => 1)), [1_000, 2_000, 4_000, 30_000]);
  assert.equal(backoffDelay(2, () => 0), 2_000);
});
