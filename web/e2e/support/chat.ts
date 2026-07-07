import { expect, type APIRequestContext, type Locator, type Page } from '@playwright/test'
import { API_URL } from './auth'

let nameSeq = 0

// A unique, human-readable display name so it can be used as a stable, unambiguous
// locator (it appears as the conversation row for the other participant).
export function uniqueDisplayName(prefix = 'User'): string {
  nameSeq += 1
  return `${prefix}-${Date.now()}-${nameSeq}-${Math.random().toString(36).slice(2, 6)}`
}

// Creates (or gets) the 1:1 conversation between the authenticated creator and the
// given participant, directly via the API. Deterministic setup — the UI only has
// to open an already-existing conversation.
export async function createDirectConversation(
  request: APIRequestContext,
  creatorAccessToken: string,
  participantUserId: string,
): Promise<string> {
  const res = await request.post(`${API_URL}/api/conversations`, {
    headers: { Authorization: `Bearer ${creatorAccessToken}` },
    data: { participantUserId },
  })
  expect(res.ok(), `create conversation failed with ${res.status()}`).toBeTruthy()
  const body = (await res.json()) as { id: string }
  return body.id
}

// Opens the conversation with `otherDisplayName` from the sidebar. On desktop the
// sidebar starts collapsed, so it is revealed first. Resolves once the message
// composer is present, i.e. the conversation is open and ready.
export async function openConversationWith(page: Page, otherDisplayName: string): Promise<void> {
  const openChats = page.getByRole('button', { name: 'Open Chats' })
  if (await openChats.isVisible()) {
    await openChats.click()
  }
  await page.getByText(otherDisplayName).click()
  await expect(page.getByPlaceholder('Message...')).toBeVisible()
}

// Types and sends a text message through the composer UI.
export async function sendMessage(page: Page, text: string): Promise<void> {
  await page.getByPlaceholder('Message...').fill(text)
  await page.getByRole('button', { name: 'Send', exact: true }).click()
}

// Locates a rendered message bubble by its text, scoped to the message list
// (elements carry id="message-<id>"). Scoping avoids matching the sidebar
// last-message preview ("You: …") or the composer textarea value.
export function messageInThread(page: Page, text: string): Locator {
  return page.locator('[id^="message-"]').filter({ hasText: text })
}
