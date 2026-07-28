import { test, expect } from '@playwright/test'
import { createUserViaApi, loginViaUi, uniqueEmail } from '../support/auth'
import { createDirectConversation, openConversationWith, uniqueDisplayName } from '../support/chat'

test.describe('Sticker pack catalog', () => {
  test('an optional pack can be added and removed from the picker', async ({ page, request }) => {
    const user = await createUserViaApi(
      request,
      uniqueEmail('sticker-user'),
      uniqueDisplayName('Sticker User'),
    )
    const peer = await createUserViaApi(
      request,
      uniqueEmail('sticker-peer'),
      uniqueDisplayName('Sticker Peer'),
    )
    await createDirectConversation(request, user.accessToken, peer.userId)

    await loginViaUi(page, request, user.email)
    await openConversationWith(page, peer.displayName)
    await page.getByTitle('Send Sticker').click()

    await page.getByRole('button', { name: 'Manage sticker packs' }).click()
    await expect(page.getByRole('heading', { name: 'Sticker packs' })).toBeVisible()
    await expect(page.getByText('Included for everyone').first()).toBeVisible()

    await page.getByRole('button', { name: 'Add Hand Gestures' }).click()
    await expect(
      page.getByRole('heading', { name: 'Hand Gestures', level: 3 }),
    ).toBeVisible()

    await page.getByRole('button', { name: 'Manage sticker packs' }).click()
    await expect(page.getByRole('heading', { name: 'Sticker packs' })).toBeVisible()
    await page.getByRole('button', { name: 'Remove Hand Gestures' }).click()
    await expect(page.getByRole('button', { name: 'Add Hand Gestures' })).toBeVisible()
  })
})
