import assert from 'node:assert/strict';
import { after, beforeEach, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { createServer } from 'vite';

// HUB-ERRORS-IN-WEB: a refused hub command must reach the user and must not look successful.
const vite = await createServer({
  root: fileURLToPath(new URL('..', import.meta.url)),
  server: { middlewareMode: true, hmr: false, ws: false, watch: null },
  appType: 'custom',
  logLevel: 'error',
  optimizeDeps: { noDiscovery: true },
});
after(() => vite.close());
// The send queue opens a channel when it loads, which would keep this process running.
Object.assign(globalThis, { window: { location: { href: '/chat' } }, BroadcastChannel: undefined });

const { createElement } = await import('react');
const { renderToString } = await import('react-dom/server');
const { signalRService } = await vite.ssrLoadModule('/src/services/signalr.ts');
const { useUiStore } = await vite.ssrLoadModule('/src/stores/uiStore.ts');
const { useChatActions } = await vite.ssrLoadModule('/src/hooks/useChatActions.ts');

let answer: () => unknown;
signalRService.connection = { state: 'Connected', invoke: async () => answer() };

let actions: ReturnType<typeof useChatActions>;
renderToString(createElement(() => {
  actions = useChatActions({ replyingTo: null, user: null });
  return null;
}));

const shown = () => useUiStore.getState().error;
beforeEach(() => useUiStore.getState().clearError());

const commands: [string, () => Promise<boolean>][] = [
  ['edit message', () => actions.editMessage('m1', 'new')],
  ['add reaction', () => actions.addReaction('m1', '+1')],
  ['remove reaction', () => actions.removeReaction('m1', '+1')],
];
for (const [name, run] of commands) {
  test(`${name}: a refusal is shown, an accepted command is silent`, async () => {
    answer = () => 'Cannot do this';
    assert.equal(await run(), false);
    assert.equal(shown(), 'Cannot do this');

    useUiStore.getState().clearError();
    answer = () => null;
    assert.equal(await run(), true);
    assert.equal(shown(), null);

    answer = () => { throw new Error('connection lost'); };
    assert.equal(await run(), false);
    assert.equal(shown(), `Failed to ${name}. Please try again.`);
  });
}

test('forward: returns the conversations that did not get the message', async () => {
  answer = () => ({ error: 'Message not forwarded to 1 of 2 conversations', refused: ['b'] });
  assert.deepEqual(await actions.forwardMessage('m1', ['a', 'b']), ['b']);
  assert.equal(shown(), 'Message not forwarded to 1 of 2 conversations');

  answer = () => { throw new Error('connection lost'); };
  assert.deepEqual(await actions.forwardMessage('m1', ['a', 'b']), ['a', 'b']);

  useUiStore.getState().clearError();
  answer = () => ({ error: null, refused: [] });
  assert.deepEqual(await actions.forwardMessage('m1', ['a', 'b']), []);
  answer = () => null; // an older API
  assert.deepEqual(await actions.forwardMessage('m1', ['a', 'b']), []);
  assert.equal(shown(), null);
});
