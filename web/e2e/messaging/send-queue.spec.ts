import { test, expect, type APIRequestContext, type Browser, type Page, type WebSocketRoute } from '@playwright/test'
import { API_URL, createUserViaApi, expectOnChatPage, loginViaUi, revealSidebar, uniqueEmail, type CreatedUser } from '../support/auth'
import { createDirectConversation, messageInThread, openConversationWith, sendMessage, uniqueDisplayName } from '../support/chat'

// F-07 / T3.5: messages survive a disconnected hub and a lost acknowledgement, and a refused
// message is visible and can be retried. The browser itself stays online in every test.

// SignalR's JSON protocol ends every message with this separator.
const SEPARATOR = '\u001e'

interface HubFrame {
  type?: number
  target?: string
  invocationId?: string
  result?: { clientMessageId?: string | null; status?: string } | null
}

const parse = (data: string | Buffer): HubFrame[] =>
  data.toString().split(SEPARATOR).filter(Boolean).map((frame) => JSON.parse(frame) as HubFrame)

// Puts `handle` between the page and the real hub; a frame it returns true for is dropped.
async function interceptHub(
  page: Page,
  handle: (from: 'page' | 'server', frame: HubFrame, socket: WebSocketRoute) => boolean | Promise<boolean>,
): Promise<void> {
  await page.routeWebSocket(/\/hubs\/chat/, (socket) => {
    const server = socket.connectToServer()
    const relay = (from: 'page' | 'server', target: WebSocketRoute) => async (data: string | Buffer) => {
      for (const frame of parse(data)) {
        if (!(await handle(from, frame, socket))) target.send(JSON.stringify(frame) + SEPARATOR)
      }
    }
    socket.onMessage(relay('page', server))
    server.onMessage(relay('server', socket))
  })
}

async function storedCopies(request: APIRequestContext, user: CreatedUser, conversationId: string, text: string): Promise<number> {
  const res = await request.get(`${API_URL}/api/messages/${conversationId}`, {
    headers: { Authorization: `Bearer ${user.accessToken}` },
  })
  expect(res.ok(), `loading messages failed with ${res.status()}`).toBeTruthy()
  return ((await res.json()) as { content?: string }[]).filter((message) => message.content === text).length
}

async function setup(browser: Browser, request: APIRequestContext, prepare: (alicePage: Page) => Promise<void>) {
  const alice = await createUserViaApi(request, uniqueEmail('alice'), uniqueDisplayName('Alice'))
  const bob = await createUserViaApi(request, uniqueEmail('bob'), uniqueDisplayName('Bob'))
  const conversationId = await createDirectConversation(request, alice.accessToken, bob.userId)
  const aliceContext = await browser.newContext()
  const bobContext = await browser.newContext()
  const alicePage = await aliceContext.newPage()
  const bobPage = await bobContext.newPage()

  await loginViaUi(bobPage, request, bob.email)
  await openConversationWith(bobPage, alice.displayName)
  await prepare(alicePage)
  await loginViaUi(alicePage, request, alice.email)
  await openConversationWith(alicePage, bob.displayName)

  return {
    alicePage,
    bobPage,
    bobName: bob.displayName,
    text: `queued ${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
    copies: (text: string) => storedCopies(request, alice, conversationId, text),
    close: async () => {
      await aliceContext.close()
      await bobContext.close()
    },
  }
}

test.describe('Send queue', () => {
  test('a message written while the hub is unreachable survives a reload and is sent later', async ({ browser, request }) => {
    const negotiate = '**/hubs/chat/negotiate**'
    const chat = await setup(browser, request, (page) => page.route(negotiate, (route) => route.abort()))
    try {
      await expect(chat.alicePage.getByText('Connection lost. Reconnecting...')).toBeVisible()
      await sendMessage(chat.alicePage, chat.text)
      await expect(messageInThread(chat.alicePage, chat.text).getByTitle('Pending')).toBeVisible()
      expect(await chat.alicePage.evaluate(() => navigator.onLine)).toBe(true)
      expect(await chat.copies(chat.text)).toBe(0)

      await chat.alicePage.reload()
      await expectOnChatPage(chat.alicePage)
      // Also shown while no conversation is open.
      await expect(chat.alicePage.getByText('Connection lost. Reconnecting...')).toBeVisible()
      await openConversationWith(chat.alicePage, chat.bobName)
      await expect(messageInThread(chat.alicePage, chat.text).getByTitle('Pending')).toBeVisible()

      await chat.alicePage.unroute(negotiate)
      await expect(messageInThread(chat.bobPage, chat.text)).toBeVisible({ timeout: 45000 })
      await expect(messageInThread(chat.alicePage, chat.text)).toHaveCount(1)
      await expect(messageInThread(chat.alicePage, chat.text).getByTitle('Pending')).toHaveCount(0)
      expect(await chat.copies(chat.text)).toBe(1)
    } finally {
      await chat.close()
    }
  })

  test('a lost acknowledgement leads to a retry but not to a second message', async ({ browser, request }) => {
    let sends = 0
    let lost = false
    const chat = await setup(browser, request, (page) =>
      interceptHub(page, async (from, frame, socket) => {
        if (from === 'page' && frame.target === 'SendMessage') sends += 1
        if (lost || from !== 'server' || !(frame.target === 'MessageSent' || frame.result?.clientMessageId)) return false
        // MessageSent would confirm the message too, so it is lost as well.
        if (frame.result?.clientMessageId) {
          lost = true
          await socket.close({ code: 1011, reason: 'test: connection lost before the acknowledgement' })
        }
        return true
      }))
    try {
      await sendMessage(chat.alicePage, chat.text)

      await expect(messageInThread(chat.bobPage, chat.text)).toBeVisible({ timeout: 15000 })
      await expect.poll(() => sends, { timeout: 30000 }).toBe(2)
      await expect(messageInThread(chat.alicePage, chat.text).getByTitle(/Đang gửi|Retrying|Pending/)).toHaveCount(0)
      await expect(messageInThread(chat.alicePage, chat.text)).toHaveCount(1)
      await expect(messageInThread(chat.bobPage, chat.text)).toHaveCount(1)
      expect(await chat.copies(chat.text)).toBe(1)
    } finally {
      await chat.close()
    }
  })

  test('a message is sent although the browser cannot store it', async ({ browser, request }) => {
    const chat = await setup(browser, request, (page) => page.addInitScript(() => {
      // A full disk: the request succeeds, then the transaction is undone.
      const put = IDBObjectStore.prototype.put
      IDBObjectStore.prototype.put = function (...args) {
        const result = put.apply(this, args)
        result.addEventListener('success', () => this.transaction.abort())
        return result
      }
    }))
    try {
      await sendMessage(chat.alicePage, chat.text)
      await expect(messageInThread(chat.bobPage, chat.text)).toBeVisible({ timeout: 15000 })
      expect(await chat.copies(chat.text)).toBe(1)
    } finally {
      await chat.close()
    }
  })

  test('a page does not go on as the user who signed in from another tab', async ({ browser, request }) => {
    const alice = await createUserViaApi(request, uniqueEmail('alice'), uniqueDisplayName('Alice'))
    const bob = await createUserViaApi(request, uniqueEmail('bob'), uniqueDisplayName('Bob'))
    await createDirectConversation(request, alice.accessToken, bob.userId)
    const context = await browser.newContext()
    try {
      const page = await context.newPage()
      await loginViaUi(page, request, alice.email)
      await context.clearCookies()
      await loginViaUi(await context.newPage(), request, bob.email)

      // Alice's access token stops working, so her page refreshes the session with the shared cookie.
      await page.route('**/api/messages/**', (route) => route.fulfill({
        status: 401,
        headers: { 'access-control-allow-origin': new URL(page.url()).origin, 'access-control-allow-credentials': 'true' },
      }), { times: 1 })
      await revealSidebar(page)
      await page.getByText(bob.displayName).click()

      // The page starts over with Bob's session and Bob's conversations.
      await expectOnChatPage(page)
      await revealSidebar(page)
      await expect(page.getByText(alice.displayName)).toBeVisible()
    } finally {
      await context.close()
    }
  })

  test('a refused message is shown as not sent and can be retried', async ({ browser, request }) => {
    let refused = false
    const chat = await setup(browser, request, (page) =>
      interceptHub(page, (from, frame, socket) => {
        if (refused || from !== 'page' || frame.target !== 'SendMessage') return false
        refused = true
        const [sent] = (frame as { arguments: { tempId: string }[] }).arguments
        const result = { clientMessageId: sent.tempId, messageId: null, status: 'failed', createdAt: null, error: 'forbidden' }
        socket.send(JSON.stringify({ type: 3, invocationId: frame.invocationId, result }) + SEPARATOR)
        return true
      }))
    try {
      await sendMessage(chat.alicePage, chat.text)
      const bubble = messageInThread(chat.alicePage, chat.text)
      await expect(bubble.getByText('Not sent')).toBeVisible()
      expect(await chat.copies(chat.text)).toBe(0)

      await bubble.getByRole('button', { name: 'Retry' }).click()

      await expect(messageInThread(chat.bobPage, chat.text)).toBeVisible({ timeout: 15000 })
      await expect(bubble).toHaveCount(1)
      await expect(bubble.getByText('Not sent')).toHaveCount(0)
      expect(await chat.copies(chat.text)).toBe(1)
    } finally {
      await chat.close()
    }
  })
})
