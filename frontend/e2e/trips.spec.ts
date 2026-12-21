import { expect, test } from '@playwright/test'
import { createTrip, register, uniqueEmail } from './helpers.ts'

test.describe('trips', () => {
  test('create, find, edit and cancel a trip', async ({ page }) => {
    await register(page, 'Tia', 'Roy', uniqueEmail('trips'))
    const id = await createTrip(page, 'Goa winter escape')
    await expect(page.getByText('Goa, India').first()).toBeVisible()

    await page.goto('/trips')
    await page.getByLabel('Search').fill('winter')
    await expect(page.getByRole('link', { name: 'Goa winter escape' })).toBeVisible()
    await page.getByLabel('Search').fill('zzzz-no-such-trip')
    await expect(page.getByText('No trips match')).toBeVisible()

    await page.goto(`/trips/${id}/edit`)
    await page.getByLabel('Trip name').fill('Goa spring escape')
    await page.getByRole('button', { name: 'Save changes' }).click()
    await expect(page.getByRole('heading', { name: 'Goa spring escape' })).toBeVisible()

    await page.getByRole('button', { name: 'Cancel trip' }).click()
    await page.getByRole('button', { name: 'Yes, cancel trip' }).click()
    await expect(page.getByText('Cancelled', { exact: true }).first()).toBeVisible()
    // A cancelled trip is locked: the edit action is gone.
    await expect(page.getByRole('link', { name: 'Edit' })).toHaveCount(0)
  })

  test('the form rejects an end date before the start date', async ({ page }) => {
    await register(page, 'Ula', 'Dev', uniqueEmail('dates'))
    await page.goto('/trips/new')
    await page.getByLabel('Trip name').fill('Backwards')
    await page.getByLabel('Destination').fill('Nowhere')
    await page.getByLabel('Start date').fill('2099-05-10')
    await page.getByLabel('End date').fill('2099-05-01')
    await page.getByLabel('Total budget').fill('100')
    await page.getByRole('button', { name: 'Create trip' }).click()
    await expect(page).toHaveURL(/\/trips\/new/)
    await expect(page.getByRole('alert').first()).toBeVisible()
  })

  test("someone else's trip is simply not found", async ({ browser, page }) => {
    await register(page, 'Vic', 'Hart', uniqueEmail('owner'))
    const id = await createTrip(page, 'Private trip')
    const other = await browser.newContext()
    const p2 = await other.newPage()
    await register(p2, 'Wil', 'Stone', uniqueEmail('stranger'))
    await p2.goto(`/trips/${id}`)
    await expect(p2.getByText(/couldn't find this trip/i)).toBeVisible()
    await expect(p2.getByText('Private trip')).toHaveCount(0)
    await other.close()
  })

  test('trip names that look like markup are shown as plain text', async ({ page }) => {
    await register(page, 'Xia', 'Fox', uniqueEmail('xss'))
    const evil = '<img src=x onerror="window.__pwned=1">'
    await createTrip(page, evil)
    await page.goto('/trips')
    await expect(page.getByRole('link', { name: evil })).toBeVisible()
    expect(await page.evaluate(() => (window as unknown as { __pwned?: number }).__pwned)).toBeUndefined()
    await expect(page.locator('img[src="x"]')).toHaveCount(0)
  })
})
