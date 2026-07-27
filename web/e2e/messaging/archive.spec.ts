import { test, expect } from '@playwright/test'
import { createUserViaApi, loginViaUi, revealSidebar, uniqueEmail } from '../support/auth'
import { createDirectConversation, messageInThread, openConversationWith, sendMessage, uniqueDisplayName } from '../support/chat'

test.describe('Conversation archiving', () => {
  test('a hidden conversation returns on a new message without affecting the other participant', async ({ browser, request }) => {
    const alice = await createUserViaApi(request, uniqueEmail('archive-alice'), uniqueDisplayName('Archive Alice'))
    const bob = await createUserViaApi(request, uniqueEmail('archive-bob'), uniqueDisplayName('Archive Bob'))
    await createDirectConversation(request, alice.accessToken, bob.userId)

    const aliceContext = await browser.newContext()
    const bobContext = await browser.newContext()
    try {
      const alicePage = await aliceContext.newPage()
      const bobPage = await bobContext.newPage()

      await loginViaUi(alicePage, request, alice.email)
      await revealSidebar(alicePage)
      const conversationRow = alicePage.getByText(bob.displayName)
      await expect(conversationRow).toBeVisible()
      await conversationRow.hover()

      alicePage.once('dialog', dialog => dialog.accept())
      await alicePage
        .getByRole('button', { name: `Hide conversation with ${bob.displayName}` })
        .click()
      await expect(alicePage.getByText(bob.displayName)).toBeHidden()

      await loginViaUi(bobPage, request, bob.email)
      await openConversationWith(bobPage, alice.displayName)
      const text = `restored ${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
      await sendMessage(bobPage, text)

      await expect(messageInThread(bobPage, text)).toBeVisible()
      await expect(alicePage.getByText(bob.displayName)).toBeVisible({ timeout: 15000 })
      await alicePage.getByText(bob.displayName).click()
      await expect(messageInThread(alicePage, text)).toBeVisible()
    } finally {
      await aliceContext.close()
      await bobContext.close()
    }
  })
})
