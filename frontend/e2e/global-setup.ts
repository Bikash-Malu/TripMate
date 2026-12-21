import { chromium } from '@playwright/test'

/**
 * Visits the app once before any test. The first visit makes Vite compile and re-optimise its dependencies, which
 * can reload the page in the middle of whichever test happens to run first. Doing it here keeps tests independent
 * of their position in the run.
 */
export default async function globalSetup() {
  const browser = await chromium.launch()
  const page = await browser.newPage()
  for (const path of ['/login', '/register', '/dashboard']) {
    await page.goto(`http://localhost:5173${path}`, { waitUntil: 'networkidle', timeout: 120_000 })
  }
  await browser.close()
}
