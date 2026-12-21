import { expect, type APIRequestContext, type Browser, type Page } from '@playwright/test'

export const PASSWORD = 'Passw0rd!OK'
export const API = 'http://localhost:5087'

let counter = 0
/** A fresh address per call, so tests never collide on the shared database. */
export const uniqueEmail = (tag = 'e2e') => `${tag}.${Date.now().toString(36)}${(counter++).toString(36)}@example.com`

export async function register(page: Page, first: string, last: string, email: string) {
  await page.goto('/register')
  await page.getByLabel('First name').fill(first)
  await page.getByLabel('Last name').fill(last)
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
  await page.getByLabel('Confirm password').fill(PASSWORD)
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
}

export async function signIn(page: Page, email: string, password = PASSWORD) {
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

/** A second person with their own browser session. */
export async function newPerson(browser: Browser, first: string, last: string) {
  const context = await browser.newContext()
  const page = await context.newPage()
  const email = uniqueEmail(first.toLowerCase())
  await register(page, first, last, email)
  return { context, page, email }
}

export const isoDate = (daysFromNow: number) => new Date(Date.now() + daysFromNow * 86_400_000).toISOString().slice(0, 10)

export async function createTrip(page: Page, name: string, destination = 'Goa, India', budget = '5000') {
  await page.goto('/trips/new')
  await page.getByLabel('Trip name').fill(name)
  await page.getByLabel('Destination').fill(destination)
  await page.getByLabel('Start date').fill(isoDate(30))
  await page.getByLabel('End date').fill(isoDate(33))
  await page.getByLabel('Total budget').fill(budget)
  await page.getByRole('button', { name: 'Create trip' }).click()
  await expect(page.getByRole('heading', { name })).toBeVisible()
  return new URL(page.url()).pathname.split('/')[2]!
}

/** The most recent email sent to an address, read from the test host's outbox. */
export async function lastEmail(request: APIRequestContext, to: string) {
  const res = await request.get(`${API}/__e2e/emails`, { params: { to } })
  const list = (await res.json()) as { subject: string; body: string }[]
  return list.at(-1)
}

/** The accept-invitation path (with its token) from an invitation email. */
export async function invitationLink(request: APIRequestContext, to: string) {
  await expect.poll(async () => (await lastEmail(request, to))?.body ?? '').toContain('token=')
  const body = (await lastEmail(request, to))!.body
  const href = /href="([^"]*invitations\/accept[^"]*)"/.exec(body)![1]!.replaceAll('&amp;', '&')
  const url = new URL(href)
  return url.pathname + url.search
}
