import { test, expect } from '@playwright/test'

// Each Playwright test runs in a fresh, unauthenticated browser context, so these
// verify the app's route guards reject anonymous access to protected pages.
test.describe('Unauthorized access protection', () => {
  for (const path of ['/chat', '/profile', '/settings']) {
    test(`anonymous access to ${path} redirects to login`, async ({ page }) => {
      await page.goto(path)

      await expect(page).toHaveURL(/\/login$/)
      await expect(page.getByRole('button', { name: 'Send OTP' })).toBeVisible()
    })
  }
})
