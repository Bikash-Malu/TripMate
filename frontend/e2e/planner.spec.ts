import { expect, test } from '@playwright/test'
import { isoDate, register, uniqueEmail } from './helpers.ts'

test('plan a trip with AI, read the itinerary, and see no map or place-check step', async ({ page }) => {
  await register(page, 'Yan', 'Bell', uniqueEmail('planner'))
  await page.goto('/planner')
  await page.getByLabel('Destination').fill('Jaipur, India')
  await page.getByLabel('Start date').fill(isoDate(40))
  await page.getByLabel('End date').fill(isoDate(41))
  await page.getByLabel('Total budget').fill('30000')
  await page.getByText('Culture', { exact: true }).click()
  await page.getByRole('button', { name: 'Generate itinerary' }).click()

  await expect(page).toHaveURL(/\/trips\/[\w-]+\/itinerary/)
  await expect(page.getByText('Day 1: exploring Jaipur, India')).toBeVisible()
  await expect(page.getByText('Old Fort 1', { exact: true })).toBeVisible()
  // Nothing is looked up on a map any more: no verification badges and no map tool.
  await expect(page.getByText(/Unverified|could not be confirmed/i)).toHaveCount(0)
  const tripId = new URL(page.url()).pathname.split('/')[2]
  await page.goto(`/trips/${tripId}`)
  await expect(page.getByRole('link', { name: /^Map/ })).toHaveCount(0)
})

test('the planner asks for what it needs instead of sending an empty request', async ({ page }) => {
  await register(page, 'Zed', 'Cole', uniqueEmail('plannerval'))
  await page.goto('/planner')
  await page.getByRole('button', { name: 'Generate itinerary' }).click()
  await expect(page).toHaveURL(/\/planner/)
  await expect(page.getByRole('alert').first()).toBeVisible()
})
