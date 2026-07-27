import { test, expect } from '@playwright/test'
import { createUserViaApi, expectOnChatPage, loginViaUi, logoutViaUi, uniqueEmail } from '../support/auth'

test.describe('Session & cookies', () => {
  test('an authenticated session persists across a page reload', async ({ page, request }) => {
    const email = uniqueEmail('session')
    await createUserViaApi(request, email, 'Session User')
    await loginViaUi(page, request, email)

    await page.reload()

    // Session is restored through the HttpOnly refresh cookie; the access token
    // is memory-only and was discarded by the page reload.
    await expectOnChatPage(page)
  })

  test('a HttpOnly refresh cookie is set on login and cleared on logout', async ({ page, request, context }) => {
    const email = uniqueEmail('cookie')
    await createUserViaApi(request, email, 'Cookie User')
    await loginViaUi(page, request, email)

    const refresh = (await context.cookies()).find((c) => c.name === 'refreshToken')
    expect(refresh, 'refreshToken cookie should be set after login').toBeTruthy()
    expect(refresh?.httpOnly, 'refresh cookie must be HttpOnly').toBe(true)

    await logoutViaUi(page)

    // After logout the server clears the cookie; the browser drops it or leaves it
    // empty.
    const afterLogout = (await context.cookies()).find((c) => c.name === 'refreshToken')
    expect(afterLogout?.value ?? '').toBe('')
  })

  test('logging out returns to login and blocks protected pages', async ({ page, request }) => {
    const email = uniqueEmail('logout')
    await createUserViaApi(request, email, 'Logout User')
    await loginViaUi(page, request, email)

    await logoutViaUi(page)

    // The protected route is no longer reachable after logout.
    await page.goto('/chat')
    await expect(page).toHaveURL(/\/login$/)
  })
})
