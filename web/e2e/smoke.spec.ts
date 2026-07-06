import { test, expect } from '@playwright/test'

// Infrastructure smoke test.
//
// Verifies the Playwright runner and a real browser launch work end-to-end,
// WITHOUT depending on the app server (the API + web `webServer` wiring is added
// in a later PR). It intentionally exercises no business flow; its only job is to
// prove the foundation is reliable so future E2E specs can build on it. Because it
// uses `page.setContent`, it needs no network and runs in any environment.
test('playwright harness launches a browser and renders a page', async ({ page }) => {
  await page.setContent('<main><h1>e2e-harness-ok</h1></main>')

  await expect(page.getByRole('heading', { name: 'e2e-harness-ok' })).toBeVisible()
})
