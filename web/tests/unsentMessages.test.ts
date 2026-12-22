import assert from 'node:assert/strict';
import { test } from 'node:test';
import { applyAck, carriedOver, confirmMessage, withUnsent } from '../src/utils/unsentMessages.ts';
import type { Message, SendAck } from '../src/types/index.ts';

const message = (fields: Partial<Message>): Message => ({
  id: 'x', conversationId: 'conv', senderId: 'alice', type: 'text', reactions: [], status: 'sent',
  isEdited: false, isForwarded: false, isDeletedForEveryone: false, createdAt: '2026-12-22T00:00:00Z', ...fields,
});
const local = message({ id: 'key', tempId: 'key', status: 'sending' });
const stored = message({ id: 'stored', tempId: 'key' });
const ack: SendAck = { clientMessageId: 'key', messageId: 'stored', status: 'sent', createdAt: '2026-12-22T00:00:01Z', error: null };

test('the acknowledgement alone confirms the local message', () => {
  const [confirmed] = applyAck([local], ack);
  assert.deepEqual([confirmed.id, confirmed.status, confirmed.createdAt], ['stored', 'sent', ack.createdAt]);
});

test('event and acknowledgement in any order leave one message', () => {
  assert.deepEqual(applyAck(confirmMessage([local], stored).messages, ack), [stored]);
  assert.equal(confirmMessage(applyAck([local], ack), stored).messages.length, 1);
  // A group broadcast was added next to the local copy.
  assert.deepEqual(applyAck([local, stored], ack), [stored]);
  assert.deepEqual(confirmMessage([local, stored], stored).messages, [stored]);
});

test('a late acknowledgement does not lower a read status', () => {
  const read = message({ id: 'stored', tempId: 'key', status: 'read' });
  assert.deepEqual(applyAck([read], ack), [read]);
});

test('a key repeated by somebody else does not replace the local message', () => {
  const foreign = message({ id: 'foreign', tempId: 'key', senderId: 'mallory' });
  assert.deepEqual(confirmMessage([local], foreign), { messages: [local], found: false });
});

test('a reloaded page keeps unsent messages and does not repeat stored ones', () => {
  const failed = message({ id: 'other', tempId: 'other', status: 'failed' });
  assert.deepEqual(withUnsent([stored], [local, failed]), [stored, failed]);
});

test('a reload keeps uploads and messages stored after the page was read, and nothing else', () => {
  const uploading = message({ id: 'image', tempId: 'image' , status: 'sending' });
  const late = message({ id: 'late', tempId: 'late', createdAt: '2026-12-22T00:00:05Z' });
  const old = message({ id: 'old', tempId: 'old', createdAt: '2026-12-21T00:00:00Z' });
  const received = message({ id: 'received', createdAt: '2026-12-22T00:00:06Z' });
  const elsewhere = message({ id: 'else', tempId: 'else', conversationId: 'other', status: 'failed' });
  const ackOf = (id: string) => (id === 'late' || id === 'old' ? ack : undefined);

  assert.deepEqual(
    carriedOver([old, late, received, uploading, elsewhere], [stored], 'conv', ackOf), [late, uploading]);
});
