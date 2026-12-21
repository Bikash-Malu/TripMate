import { defineConfig, devices } from '@playwright/test'

const CI = !!process.env.CI

/**
 * Browser tests run against a real API (backend/tests/TripMateAI.E2EHost: the production pipeline with a throwaway
 * SQLite database and fake Gemini/Google/email) and the real Vite dev server. Nothing here touches the outside world.
 */
export default defineConfig({
  testDir: './e2e',
  globalSetup: './e2e/global-setup.ts',
  timeout: 60_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 1,
  retries: 1, // a single retry absorbs a slow machine; a real bug fails twice
  forbidOnly: CI,
  reporter: CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: 'http://localhost:5173',
    trace: CI ? 'retain-on-failure' : 'off', // local trace files hit EBUSY lock errors on Windows
    screenshot: CI ? 'only-on-failure' : 'off',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: [
    {
      command: 'dotnet run --project ../backend/tests/TripMateAI.E2EHost --no-launch-profile',
      url: 'http://localhost:5087/api/health',
      timeout: 180_000,
      // Never reuse: if your real API is on port 5087 the tests would register throwaway users in your real database.
      // With this set, Playwright stops with "port already used" instead. Stop your API before running the browser tests.
      reuseExistingServer: false,
    },
    {
      command: 'npm run dev -- --port 5173 --strictPort',
      url: 'http://localhost:5173',
      timeout: 60_000,
      reuseExistingServer: !CI,
    },
  ],
})
