import { expect, test } from '@playwright/test'
import { PASSWORD, register, signIn, uniqueEmail } from './helpers.ts'

test.describe('authentication', () => {
  test('a visitor is sent to sign in and comes back to the page they wanted', async ({ page }) => {
    const email = uniqueEmail('auth')
    await register(page, 'Ann', 'Lee', email)
    await page.getByRole('button', { name: 'Sign out' }).click()
    await expect(page).toHaveURL(/\/login/)

    await page.goto('/trips')
    await expect(page).toHaveURL(/\/login/)
    await signIn(page, email)
    await expect(page).toHaveURL(/\/trips$/)
    await expect(page.getByRole('heading', { name: 'My trips' })).toBeVisible()
  })

  test('registering signs you in, and a reload keeps you signed in', async ({ page }) => {
    await register(page, 'Raj', 'Patel', uniqueEmail('reload'))
    await expect(page.getByText('Welcome back, Raj.')).toBeVisible()
    await page.reload()
    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible()
  })

  test('signing out ends the session for real', async ({ page }) => {
    await register(page, 'Sam', 'Ng', uniqueEmail('signout'))
    await page.getByRole('button', { name: 'Sign out' }).click()
    await page.goto('/dashboard')
    await expect(page).toHaveURL(/\/login/)
    await page.reload() // the refresh cookie was revoked, so reloading cannot sign back in
    await expect(page).toHaveURL(/\/login/)
  })

  test('a wrong password is refused with a message and nothing is revealed', async ({ page }) => {
    const email = uniqueEmail('wrong')
    await register(page, 'Wes', 'Kim', email)
    await page.getByRole('button', { name: 'Sign out' }).click()
    await signIn(page, email, 'NotMyPassword1')
    await expect(page.getByRole('alert')).toBeVisible()
    await expect(page).toHaveURL(/\/login/)
  })

  test('the form explains mistakes before sending anything', async ({ page }) => {
    await page.goto('/register')
    await page.getByLabel('First name').fill('A')
    await page.getByLabel('Last name').fill('B')
    await page.getByLabel('Email').fill('not-an-email')
    await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
    await page.getByLabel('Confirm password').fill('different')
    await page.getByRole('button', { name: 'Create account' }).click()
    await expect(page).toHaveURL(/\/register/)
    await expect(page.getByRole('alert').first()).toBeVisible()
  })

  test('the session token never sits where page scripts can read it', async ({ page }) => {
    await register(page, 'Tess', 'Ode', uniqueEmail('storage'))
    const exposed = await page.evaluate(() => ({
      cookie: document.cookie,
      local: JSON.stringify({ ...localStorage }),
      session: JSON.stringify({ ...sessionStorage }),
    }))
    expect(exposed.cookie).not.toContain('tm_refresh')
    expect(`${exposed.local}${exposed.session}`).not.toMatch(/eyJ[\w-]+\.[\w-]+\./) // no JWT in web storage
    const cookies = await page.context().cookies()
    const refresh = cookies.find((c) => c.name === 'tm_refresh')
    expect(refresh?.httpOnly).toBe(true)
    expect(refresh?.sameSite).toBe('Lax')
  })
})
