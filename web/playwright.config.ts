import { defineConfig, devices } from '@playwright/test'

// Minimal Playwright foundation for the E2E roadmap.
//
// This PR is infrastructure-only: it establishes a reliable browser test runner
// that future PRs build on. Deliberately NOT wired here (added in later PRs):
//   - a `webServer` block that boots the API + web app + infra, and
//   - a concrete `baseURL` for authenticated business-flow specs.
// Until then, `E2E_BASE_URL` is read from the environment so a later PR can point
// the suite at a served origin without changing this file's shape.
const isCI = !!process.env.CI

export default defineConfig({
  testDir: './e2e',
  // Fail the build if a test was accidentally committed with `test.only`.
  forbidOnly: isCI,
  // Retry only in CI to absorb transient flakiness; keep local runs strict.
  retries: isCI ? 2 : 0,
  // Deterministic ordering in CI; parallel locally for speed.
  workers: isCI ? 1 : undefined,
  fullyParallel: true,
  reporter: 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL,
    // Capture a trace on retry so future full-stack failures are debuggable.
    trace: 'on-first-retry',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
})
