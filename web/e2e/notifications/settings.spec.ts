import { test, expect } from '@playwright/test'
import { createUserViaApi, loginViaUi, uniqueEmail } from '../support/auth'
import { createDirectConversation, uniqueDisplayName } from '../support/chat'

test.describe('Browser notifications', () => {
  test('settings expose Web Push readiness and notification links open a conversation', async ({ page, request }) => {
    const user = await createUserViaApi(
      request,
      uniqueEmail('notification-user'),
      uniqueDisplayName('Notification User'),
    )
    const peer = await createUserViaApi(
      request,
      uniqueEmail('notification-peer'),
      uniqueDisplayName('Notification Peer'),
    )
    const conversationId = await createDirectConversation(
      request,
      user.accessToken,
      peer.userId,
    )

    await loginViaUi(page, request, user.email)
    await page.goto('/settings')
    await expect(
      page.getByRole('heading', { name: 'Browser notifications' }),
    ).toBeVisible()
    await expect(
      page.getByText('Web Push is not configured on this server.'),
    ).toBeVisible()
    await expect(
      page.getByRole('button', { name: 'Enable notifications' }),
    ).toBeDisabled()

    await page.goto(`/chat?conversationId=${conversationId}`)
    await expect(
      page.getByRole('heading', { name: peer.displayName }),
    ).toBeVisible()
    await expect(page).toHaveURL(/\/chat$/)
  })
})
