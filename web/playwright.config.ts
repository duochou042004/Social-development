import { defineConfig, devices } from '@playwright/test'

// Playwright configuration for the E2E suite.
//
// Services (API + web + infra) are orchestrated OUTSIDE Playwright — locally via
// docker-compose + the served web build, and in CI via the `e2e` workflow job.
// Playwright only drives a browser against `baseURL`, so this config stays simple
// and environment-agnostic. Override `E2E_BASE_URL` (browser origin) and
// `E2E_API_URL` (used by tests to read OTPs from the test-support endpoint) to
// point at a different deployment.
const isCI = !!process.env.CI

export default defineConfig({
  testDir: './e2e',
  // Fail the build if a test was accidentally committed with `test.only`.
  forbidOnly: isCI,
  // Retry only in CI to absorb transient infrastructure flakiness; keep local
  // runs strict so real flakiness surfaces immediately.
  retries: isCI ? 2 : 0,
  // Single worker in CI keeps the shared backend deterministic; parallel locally.
  workers: isCI ? 1 : undefined,
  fullyParallel: true,
  reporter: isCI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
    // Diagnostics kept cheap on green runs, rich on failures.
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
    launchOptions: {
      // Force `localhost` to resolve to IPv4. Chromium prefers IPv6 (`::1`), but
      // the served web/API are published on IPv4 only (podman locally, service
      // ports in CI), which otherwise yields ERR_SOCKET_NOT_CONNECTED. Resolution
      // is remapped but the `Origin` header stays `localhost`, so CORS and the
      // same-site refresh cookie continue to behave exactly as in a browser.
      args: ['--host-resolver-rules=MAP localhost 127.0.0.1'],
    },
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
})
