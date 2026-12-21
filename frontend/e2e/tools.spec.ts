import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { createTrip, register, uniqueEmail } from './helpers.ts'

const PDF = Buffer.from('%PDF-1.4\n1 0 obj<<>>endobj\n%%EOF')

test.describe('trip tools', () => {
  test('documents: upload, download the same bytes, and delete', async ({ page }) => {
    await register(page, 'Dee', 'Fry', uniqueEmail('docs'))
    const id = await createTrip(page, 'Documents trip')
    await page.goto(`/trips/${id}/documents`)

    await page.getByLabel('File').setInputFiles({ name: 'flight.pdf', mimeType: 'application/pdf', buffer: PDF })
    await page.getByRole('button', { name: 'Upload' }).click()
    await expect(page.getByText('Document added.')).toBeVisible()
    await expect(page.getByRole('list', { name: 'Documents' }).getByText('flight.pdf')).toBeVisible()

    const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Download flight.pdf' }).click()])
    expect(download.suggestedFilename()).toBe('flight.pdf')
    expect((await readFile(await download.path())).equals(PDF)).toBe(true)

    await page.getByRole('button', { name: 'Delete flight.pdf' }).click()
    await expect(page.getByText('Document removed.')).toBeVisible()
    await expect(page.getByText(/No documents yet/)).toBeVisible()
  })

  test('documents: a program renamed to .pdf is refused by the server', async ({ page }) => {
    await register(page, 'Eli', 'Gray', uniqueEmail('fake'))
    const id = await createTrip(page, 'Fake file trip')
    await page.goto(`/trips/${id}/documents`)
    await page.getByLabel('File').setInputFiles({ name: 'invoice.pdf', mimeType: 'application/pdf', buffer: Buffer.from('MZ\x90\x00 this is not a pdf') })
    await page.getByRole('button', { name: 'Upload' }).click()
    await expect(page.getByText(/do not match its type/)).toBeVisible()
    await expect(page.getByText(/No documents yet/)).toBeVisible()
  })

  test('documents: a disallowed type is stopped in the browser', async ({ page }) => {
    await register(page, 'Fay', 'Hill', uniqueEmail('exe'))
    const id = await createTrip(page, 'Exe trip')
    await page.goto(`/trips/${id}/documents`)
    await page.getByLabel('File').setInputFiles({ name: 'setup.exe', mimeType: 'application/octet-stream', buffer: Buffer.from('MZ') })
    await expect(page.getByRole('alert')).toContainText('not allowed')
    await expect(page.getByRole('button', { name: 'Upload' })).toBeDisabled()
  })

  test('assistant: ask a question and get an answer, then follow up', async ({ page }) => {
    await register(page, 'Gus', 'Ivy', uniqueEmail('ai'))
    const id = await createTrip(page, 'Assistant trip')
    await page.goto(`/trips/${id}/assistant`)
    const box = page.getByLabel('Your question')
    await box.fill('What should I pack?')
    await box.press('Enter')
    await expect(page.getByRole('log').getByText('Here is a tip about: What should I pack?')).toBeVisible()
    await box.fill('And the weather?')
    await page.getByRole('button', { name: /Send/ }).click()
    await expect(page.getByRole('log').getByText('Here is a tip about: And the weather?')).toBeVisible()
  })

  test('analytics: a new trip shows zeros, not errors', async ({ page }) => {
    await register(page, 'Hal', 'Joy', uniqueEmail('stats'))
    const id = await createTrip(page, 'Quiet trip', 'Goa', '2500')
    await page.goto(`/trips/${id}/analytics`)
    await expect(page.getByRole('heading', { name: 'Trip analytics' })).toBeVisible()
    await expect(page.getByText('Left to spend')).toBeVisible()
    await expect(page.getByText('No contribution targets have been set.')).toBeVisible()
  })

  test('favorites: star a trip, then find it on the favorites page', async ({ page }) => {
    await register(page, 'Ida', 'Kane', uniqueEmail('fav'))
    await createTrip(page, 'Starred trip')
    await page.getByRole('button', { name: 'Add trip to favorites' }).click()
    await expect(page.getByRole('button', { name: 'Remove trip from favorites' })).toBeVisible()
    await page.goto('/favorites')
    await expect(page.getByRole('list', { name: 'Favorite trips' }).getByRole('link', { name: 'Starred trip' })).toBeVisible()
  })
})
