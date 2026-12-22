import assert from 'node:assert/strict';
import { test } from 'node:test';
import { isTokenExpiring, tokenUserId } from '../src/services/authToken.ts';
import { indexedDBService } from '../src/services/indexedDB.ts';

test('a write undone at commit is reported as failed, although its request succeeded', async () => {
  let outcome: 'commit' | 'abort' = 'abort';
  const transaction = () => {
    const tx: Record<string, unknown> = { error: new Error('QuotaExceededError') };
    const run = () => {
      const request: { onsuccess?: () => void } = {};
      setImmediate(() => {
        request.onsuccess?.();
        setImmediate(() => (tx[outcome === 'commit' ? 'oncomplete' : 'onabort'] as () => void)?.());
      });
      return request;
    };
    tx.objectStore = () => ({ put: run, delete: run });
    return tx;
  };
  const open: { result: unknown; onsuccess?: () => void } = { result: { transaction } };
  Object.assign(globalThis, { indexedDB: { open: () => { setImmediate(() => open.onsuccess?.()); return open; } } });
  const item = { id: 'm1', conversationId: 'c', type: 'text' as const, timestamp: 1, retryCount: 0 };

  await assert.rejects(indexedDBService.putPendingMessage(item), /QuotaExceededError/);
  await assert.rejects(indexedDBService.deletePendingMessage('m1'), /QuotaExceededError/);
  outcome = 'commit';
  await indexedDBService.putPendingMessage(item);
  await indexedDBService.deletePendingMessage('m1');
});

test('the user and expiry are read from the access token', () => {
  const token = `x.${btoa(JSON.stringify({ nameid: 'alice', exp: 1_000 }))}.x`;
  assert.equal(tokenUserId(token), 'alice');
  assert.equal(isTokenExpiring(token, 980_000), false);
  assert.equal(isTokenExpiring(token, 995_000), true);
  assert.equal(tokenUserId(''), undefined);
  assert.equal(isTokenExpiring('unreadable'), false);
});
