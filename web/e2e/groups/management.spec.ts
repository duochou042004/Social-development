import { test, expect } from '@playwright/test'
import { createUserViaApi, loginViaUi, uniqueEmail } from '../support/auth'
import {
  createGroupViaApi,
  memberCard,
  openConversationWith,
  openGroupManagement,
  uniqueDisplayName,
} from '../support/chat'

let groupSeq = 0
function uniqueGroupName(): string {
  groupSeq += 1
  return `Group-${Date.now()}-${groupSeq}-${Math.random().toString(36).slice(2, 6)}`
}

test.describe('Group management', () => {
  test('the management modal shows members with their roles', async ({ page, request }) => {
    const owner = await createUserViaApi(request, uniqueEmail('owner'), uniqueDisplayName('Owner'))
    const bob = await createUserViaApi(request, uniqueEmail('member'), uniqueDisplayName('Bob'))
    const groupName = uniqueGroupName()
    await createGroupViaApi(request, owner.accessToken, groupName, [bob.userId])

    await loginViaUi(page, request, owner.email)
    await openConversationWith(page, groupName)

    // The header subtitle also confirms the viewer's own role.
    await openGroupManagement(page, '2 members · Owner')

    await expect(memberCard(page, owner.displayName)).toContainText('Owner')
    await expect(memberCard(page, bob.displayName)).toContainText('Member')
  })

  test('promoting a member to Admin updates both the owner view and the member in real time', async ({
    browser,
    request,
  }) => {
    const owner = await createUserViaApi(request, uniqueEmail('owner'), uniqueDisplayName('Owner'))
    const bob = await createUserViaApi(request, uniqueEmail('member'), uniqueDisplayName('Bob'))
    const groupName = uniqueGroupName()
    await createGroupViaApi(request, owner.accessToken, groupName, [bob.userId])

    const bobContext = await browser.newContext()
    const ownerContext = await browser.newContext()
    try {
      const bobPage = await bobContext.newPage()
      const ownerPage = await ownerContext.newPage()

      // Bob (the affected client) opens the group first so his SignalR connection
      // is established before the owner acts. His header shows his current role.
      await loginViaUi(bobPage, request, bob.email)
      await openConversationWith(bobPage, groupName)
      await expect(bobPage.getByText('2 members · Member')).toBeVisible()

      await loginViaUi(ownerPage, request, owner.email)
      await openConversationWith(ownerPage, groupName)
      await openGroupManagement(ownerPage, '2 members · Owner')

      // Owner promotes Bob. The card's action button is "Admin" while Bob is a
      // Member and flips to "Demote" once the promotion has been applied.
      const bobCard = memberCard(ownerPage, bob.displayName)
      await expect(bobCard).toContainText('Member')
      await bobCard.getByRole('button', { name: 'Admin' }).click()

      // Owner view reflects the new role after the refresh.
      await expect(bobCard.getByRole('button', { name: 'Demote' })).toBeVisible()
      await expect(bobCard).toContainText('Admin')

      // The affected client observes the change live (GroupUpdated over SignalR
      // reloads his conversations): his header role flips without any action.
      await expect(bobPage.getByText('2 members · Admin')).toBeVisible({ timeout: 15000 })
    } finally {
      await bobContext.close()
      await ownerContext.close()
    }
  })
})
