import assert from 'node:assert/strict';
import { after, beforeEach, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import { createServer } from 'vite';

// api.ts reads import.meta.env, so Vite loads it. The page and the server are fakes.
const vite = await createServer({
  root: fileURLToPath(new URL('..', import.meta.url)),
  server: { middlewareMode: true, hmr: false, ws: false, watch: null },
  appType: 'custom',
  logLevel: 'error',
  optimizeDeps: { noDiscovery: true },
});
after(() => vite.close());

const page = { location: { href: '/chat' } };
Object.assign(globalThis, { window: page });

let requests: { url: string; lock: string | null; timeout?: number }[];
let heldLock: string | null;
let sessionUser: string | null; // null: the server refuses the refresh
const locks = {
  async request(name: string, action: () => Promise<unknown>) {
    heldLock = name;
    try {
      return await action();
    } finally {
      heldLock = null;
    }
  },
};
const useLocks = (value: typeof locks | undefined) =>
  Object.defineProperty(navigator, 'locks', { configurable: true, value });

const tokenOf = (userId: string) => `x.${btoa(JSON.stringify({ nameid: userId }))}.x`;

axios.defaults.adapter = async (config: InternalAxiosRequestConfig) => {
  requests.push({ url: config.url!, lock: heldLock, timeout: config.timeout });
  const response = { data: {}, status: 200, statusText: '', headers: {}, config };
  if (!config.url!.startsWith('/auth/') || !sessionUser) {
    throw new AxiosError('expired', undefined, config, undefined, { ...response, status: 401 });
  }
  return { ...response, data: { accessToken: tokenOf(sessionUser), user: { id: sessionUser } } };
};

// A new module instance is a new page.
async function openPage() {
  vite.moduleGraph.invalidateAll();
  const { apiService } = await vite.ssrLoadModule('/src/services/api.ts');
  const { authTokenStore } = await vite.ssrLoadModule('/src/services/authToken.ts');
  return { apiService, authTokenStore };
}

beforeEach(() => {
  requests = [];
  heldLock = null;
  sessionUser = 'alice';
  page.location.href = '/chat';
  useLocks(locks);
});

test('a session of another user ends the page at once and is not asked for again', async () => {
  const { apiService, authTokenStore } = await openPage();
  authTokenStore.set(tokenOf('alice'));
  sessionUser = 'bob';

  // The hub calls refreshSession itself, so nothing else handles the error.
  await assert.rejects(apiService.refreshSession());
  assert.equal(authTokenStore.get(), null);
  assert.equal(page.location.href, '/login');

  // Hub retries, and a 401 before the page unloads.
  await assert.rejects(apiService.refreshSession());
  await assert.rejects(apiService.getCurrentUser());
  assert.equal(authTokenStore.get(), null);
  assert.equal(requests.filter(({ url }) => url === '/auth/refresh-token').length, 1);
});

test('after a refused refresh a second 401 does not accept the session of another user', async () => {
  const { apiService, authTokenStore } = await openPage();
  authTokenStore.set(tokenOf('alice'));
  sessionUser = null;
  await assert.rejects(apiService.getCurrentUser());
  assert.equal(page.location.href, '/login');

  // Another tab signs in before this page unloads.
  sessionUser = 'bob';
  await assert.rejects(apiService.getCurrentUser());

  assert.equal(authTokenStore.get(), null);
  assert.equal(requests.filter(({ url }) => url === '/auth/refresh-token').length, 1);
});

// Otherwise /login would load itself again and again for a visitor without a session.
test('a refused first refresh stays on the page, and signing in works', async () => {
  const { apiService } = await openPage();
  sessionUser = null;
  await assert.rejects(apiService.refreshSession());
  assert.equal(page.location.href, '/chat');

  sessionUser = 'alice';
  await apiService.login({ email: 'a@example.com', otp: '123456' });
  await apiService.refreshSession();
});

test('the first refresh of a page and a refresh of the same user go on', async () => {
  const { apiService, authTokenStore } = await openPage();

  for (let i = 0; i < 2; i++) {
    const { accessToken } = await apiService.refreshSession();
    authTokenStore.set(accessToken);
  }

  assert.equal(requests.length, 2);
  assert.equal(page.location.href, '/chat');
});

test('sign-in and refresh wait for each other across tabs', async () => {
  const { apiService } = await openPage();

  await apiService.login({ email: 'a@example.com', otp: '123456' });
  await apiService.register({ email: 'a@example.com', otp: '123456', displayName: 'A' });
  await apiService.refreshSession();

  // The timeout keeps a request without an answer from blocking the other tabs.
  assert.deepEqual(requests, ['/auth/login', '/auth/register', '/auth/refresh-token']
    .map((url) => ({ url, lock: 'refresh-session', timeout: 30_000 })));
});

test('sign-in works without Web Locks', async () => {
  useLocks(undefined);
  const { apiService } = await openPage();

  const { user } = await apiService.login({ email: 'a@example.com', otp: '123456' });

  assert.equal(user.id, 'alice');
});
