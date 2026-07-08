import { expect, type APIRequestContext, type Page } from '@playwright/test'

// Base URL of the API for direct (non-browser) calls made by tests: reading OTPs
// from the test-support endpoint and setting up users. Not subject to CORS
// because these run from Node, not the browser.
export const API_URL = process.env.E2E_API_URL ?? 'http://localhost:5071'

let sequence = 0

// A globally-unique email per call so every test owns independent data and tests
// never collide regardless of order or parallelism.
export function uniqueEmail(prefix = 'e2e'): string {
  sequence += 1
  const rand = Math.random().toString(36).slice(2, 8)
  return `${prefix}-${Date.now()}-${sequence}-${rand}@example.com`
}

// Reads the current OTP for an email from the Development/Testing-only support
// endpoint (see TestingSupportController). Fails loudly if none was issued.
export async function fetchOtp(request: APIRequestContext, email: string): Promise<string> {
  const res = await request.get(`${API_URL}/api/testing/last-otp`, { params: { email } })
  expect(res.ok(), `GET /api/testing/last-otp failed with ${res.status()}`).toBeTruthy()
  const body = (await res.json()) as { otp: string | null }
  expect(body.otp, `no OTP was issued for ${email}`).toBeTruthy()
  return body.otp as string
}

// Returns a valid 6-digit OTP guaranteed to differ from the real one, so
// negative tests are deterministic (never accidentally correct).
export function wrongOtp(realOtp: string): string {
  return realOtp === '000000' ? '111111' : '000000'
}

export interface CreatedUser {
  userId: string
  email: string
  displayName: string
  accessToken: string
}

// Creates a registered user directly via the API and returns their identity.
// Used to set up state for tests whose subject is login/session/messaging rather
// than the registration UI.
export async function createUserViaApi(
  request: APIRequestContext,
  email: string,
  displayName = 'E2E User',
): Promise<CreatedUser> {
  const send = await request.post(`${API_URL}/api/auth/send-otp`, { data: { email } })
  expect(send.ok(), `send-otp failed with ${send.status()}`).toBeTruthy()
  const otp = await fetchOtp(request, email)
  const register = await request.post(`${API_URL}/api/auth/register`, {
    data: { email, otp, displayName },
  })
  expect(register.ok(), `register failed with ${register.status()}`).toBeTruthy()
  const body = (await register.json()) as { accessToken: string; user: { id: string } }
  return { userId: body.user.id, email, displayName, accessToken: body.accessToken }
}

// A stable indicator that we are authenticated and on the chat page: the empty
// "no conversation selected" panel is always shown on a fresh login, regardless
// of the (responsive, collapsible) sidebar state.
export async function expectOnChatPage(page: Page): Promise<void> {
  await expect(page).toHaveURL(/\/chat$/)
  await expect(page.getByRole('heading', { name: 'Select a chat' })).toBeVisible()
}

// Drives the login UI for an existing user through to the chat page.
export async function loginViaUi(page: Page, request: APIRequestContext, email: string): Promise<void> {
  await page.goto('/login')
  await page.getByPlaceholder('you@example.com').fill(email)
  await page.getByRole('button', { name: 'Send OTP' }).click()
  // The OTP input appearing proves send-otp completed and the code is stored.
  await expect(page.getByPlaceholder('123456')).toBeVisible()
  const otp = await fetchOtp(request, email)
  await page.getByPlaceholder('123456').fill(otp)
  await page.getByRole('button', { name: 'Login', exact: true }).click()
  await expectOnChatPage(page)
}

// Reveals the conversation sidebar if it is collapsed (the desktop default is
// collapsed, showing an "Open Chats" button in the empty state). Safe to call
// when the sidebar is already open.
export async function revealSidebar(page: Page): Promise<void> {
  const openChats = page.getByRole('button', { name: 'Open Chats' })
  if (await openChats.isVisible()) {
    await openChats.click()
  }
}

// Logs out via the UI. The Logout control lives in the sidebar, so it is
// revealed first.
export async function logoutViaUi(page: Page): Promise<void> {
  await revealSidebar(page)
  await page.getByRole('button', { name: 'Logout' }).click()
  await expect(page).toHaveURL(/\/login$/)
}
