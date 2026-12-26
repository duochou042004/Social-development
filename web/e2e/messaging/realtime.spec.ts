import { test, expect } from '@playwright/test'
import { createUserViaApi, loginViaUi, uniqueEmail } from '../support/auth'
import { createDirectConversation, messageInThread, openConversationWith, sendMessage, uniqueDisplayName } from '../support/chat'

test.describe('Realtime messaging', () => {
  test('a text message is delivered in real time to both participants', async ({ browser, request }) => {
    // Deterministic setup via the API: two users and their 1:1 conversation.
    const alice = await createUserViaApi(request, uniqueEmail('alice'), uniqueDisplayName('Alice'))
    const bob = await createUserViaApi(request, uniqueEmail('bob'), uniqueDisplayName('Bob'))
    await createDirectConversation(request, alice.accessToken, bob.userId)

    // Two fully isolated browser contexts → independent cookies, storage and
    // SignalR connections, mirroring two real users on two devices.
    const bobContext = await browser.newContext()
    const aliceContext = await browser.newContext()
    try {
      const bobPage = await bobContext.newPage()
      const alicePage = await aliceContext.newPage()

      // The receiver (Bob) signs in and opens the conversation first, so his
      // SignalR connection is well established before the sender acts.
      await loginViaUi(bobPage, request, bob.email)
      await openConversationWith(bobPage, alice.displayName)

      await loginViaUi(alicePage, request, alice.email)
      await openConversationWith(alicePage, bob.displayName)

      // Only a group or channel header has a line under the name.
      const headerName = alicePage.getByRole('heading', { name: bob.displayName })
      await expect(headerName).toBeVisible()
      await expect(headerName.locator('xpath=following-sibling::p')).toHaveCount(0)

      const text = `realtime ${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
      await sendMessage(alicePage, text)

      // Sender renders their own message, and the receiver sees it delivered live
      // over SignalR. Both are web-first assertions (no fixed sleeps); the receiver
      // timeout only bounds SignalR delivery latency.
      await expect(messageInThread(alicePage, text)).toBeVisible()
      await expect(messageInThread(bobPage, text)).toBeVisible({ timeout: 15000 })
    } finally {
      await bobContext.close()
      await aliceContext.close()
    }
  })
})
