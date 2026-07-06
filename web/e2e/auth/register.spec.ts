import { test, expect } from '@playwright/test'
import { expectOnChatPage, fetchOtp, uniqueEmail, wrongOtp } from '../support/auth'

test.describe('Registration', () => {
  test('a new user registers with a valid OTP and lands on the chat page', async ({ page, request }) => {
    const email = uniqueEmail('register')

    await page.goto('/register')
    await page.getByPlaceholder('you@example.com').fill(email)
    await page.getByRole('button', { name: 'Continue' }).click()

    await expect(page.getByPlaceholder('123456')).toBeVisible()
    const otp = await fetchOtp(request, email)
    await page.getByPlaceholder('123456').fill(otp)
    await page.getByRole('button', { name: 'Verify' }).click()

    await page.getByPlaceholder('Your Name').fill('New User')
    await page.getByRole('button', { name: 'Create Account' }).click()

    await expectOnChatPage(page)
  })

  test('registration is rejected when the OTP is invalid', async ({ page, request }) => {
    const email = uniqueEmail('register-badotp')

    await page.goto('/register')
    await page.getByPlaceholder('you@example.com').fill(email)
    await page.getByRole('button', { name: 'Continue' }).click()

    await expect(page.getByPlaceholder('123456')).toBeVisible()
    // The register OTP step only checks length client-side; the server validates
    // at account creation. Submit a valid-length but incorrect code.
    const realOtp = await fetchOtp(request, email)
    await page.getByPlaceholder('123456').fill(wrongOtp(realOtp))
    await page.getByRole('button', { name: 'Verify' }).click()

    await page.getByPlaceholder('Your Name').fill('Should Not Register')
    await page.getByRole('button', { name: 'Create Account' }).click()

    await expect(page.getByText('Registration failed. Please try again.')).toBeVisible()
    await expect(page).toHaveURL(/\/register$/)
  })
})
