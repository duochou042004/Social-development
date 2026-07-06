import { test, expect, type Page } from '@playwright/test'
import { createUserViaApi, fetchOtp, loginViaUi, uniqueEmail, wrongOtp } from '../support/auth'

// Drives the login form to the OTP step for the given email (requests an OTP and
// waits for the code input to appear).
async function gotoLoginOtpStep(page: Page, email: string): Promise<void> {
  await page.goto('/login')
  await page.getByPlaceholder('you@example.com').fill(email)
  await page.getByRole('button', { name: 'Send OTP' }).click()
  await expect(page.getByPlaceholder('123456')).toBeVisible()
}

async function submitOtp(page: Page, otp: string): Promise<void> {
  await page.getByPlaceholder('123456').fill(otp)
  await page.getByRole('button', { name: 'Login', exact: true }).click()
}

// The security-relevant invariant for a rejected login: no authenticated session
// is created, so the protected chat route remains inaccessible. (The app does not
// surface an inline error on a 401 login — its axios interceptor treats the 401
// as an expired session and enters a silent-refresh path — so we assert the
// observable, deterministic outcome rather than any error UI.)
async function expectNotAuthenticated(page: Page): Promise<void> {
  await expect(page).toHaveURL(/\/login$/)
  await page.goto('/chat')
  await expect(page).toHaveURL(/\/login$/)
}

test.describe('Login', () => {
  test('an existing user logs in with a valid OTP and lands on the chat page', async ({ page, request }) => {
    const email = uniqueEmail('login')
    await createUserViaApi(request, email, 'Login User')

    await loginViaUi(page, request, email)
  })

  test('login is rejected with an invalid OTP', async ({ page, request }) => {
    const email = uniqueEmail('login-badotp')
    await createUserViaApi(request, email, 'Login User')

    await gotoLoginOtpStep(page, email)
    // Derive a wrong code from the one actually issued so it can never coincide.
    const realOtp = await fetchOtp(request, email)
    await submitOtp(page, wrongOtp(realOtp))

    await expectNotAuthenticated(page)
  })

  test('login is rejected for an unknown user', async ({ page, request }) => {
    // Never registered. A correct OTP can still be requested, but login must fail
    // because the account does not exist.
    const email = uniqueEmail('login-unknown')

    await gotoLoginOtpStep(page, email)
    const otp = await fetchOtp(request, email)
    await submitOtp(page, otp)

    await expectNotAuthenticated(page)
  })
})
