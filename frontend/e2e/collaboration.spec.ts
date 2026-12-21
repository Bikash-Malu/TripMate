import { expect, test } from '@playwright/test'
import { createTrip, invitationLink, newPerson, register, uniqueEmail } from './helpers.ts'

test('invite a friend, share the cost, and settle up', async ({ browser, page, request }) => {
  // Ann plans a trip and invites Bob.
  await register(page, 'Ann', 'Lee', uniqueEmail('ann'))
  const tripId = await createTrip(page, 'Lisbon long weekend', 'Lisbon, Portugal', '9000')

  const bob = await newPerson(browser, 'Bob', 'Ray')
  await page.getByRole('form', { name: 'Invite someone' }).getByLabel('Email').fill(bob.email)
  await page.getByRole('button', { name: 'Send invitation' }).click()
  await expect(page.getByRole('list', { name: 'Pending invitations' }).getByText(bob.email)).toBeVisible()

  // Bob follows the emailed link and joins.
  await bob.page.goto(await invitationLink(request, bob.email))
  await bob.page.getByRole('button', { name: 'Accept invitation' }).click()
  await expect(bob.page.getByRole('heading', { name: 'Lisbon long weekend' })).toBeVisible()

  // Ann is told, and now sees two members.
  await page.goto('/notifications')
  await expect(page.getByText(/Bob Ray joined/)).toBeVisible()
  await page.goto(`/trips/${tripId}`)
  await expect(page.getByRole('list', { name: 'Trip members' }).getByRole('listitem')).toHaveCount(2)

  // Ann pays 90 for dinner, split equally with Bob.
  await page.goto(`/trips/${tripId}/expenses`)
  await page.getByRole('button', { name: 'Add expense' }).click()
  const form = page.getByRole('form', { name: 'Add expense' })
  await form.getByLabel('What was it for?').fill('Dinner')
  await form.getByLabel('Amount', { exact: true }).fill('90')
  await form.getByRole('button', { name: 'Add expense' }).click()
  await expect(page.getByText('Expense added.')).toBeVisible()
  await expect(page.getByRole('list', { name: 'Expenses' }).getByText('Dinner')).toBeVisible()

  // Both see who owes whom.
  await expect(page.getByText(/owes\s+₹\s?45/).first()).toBeVisible() // 90 split two ways
  await bob.page.goto(`/trips/${tripId}/expenses`)
  await expect(bob.page.getByText(/owes\s+₹\s?45/).first()).toBeVisible()
  await expect(bob.page.getByRole('list', { name: 'Expenses' }).getByText('Dinner')).toBeVisible()

  // Bob's header shows his unread notifications.
  await expect(bob.page.getByRole('link', { name: /Notifications, \d+ unread/ })).toBeVisible()

  // The analytics page agrees with the ledger.
  await page.goto(`/trips/${tripId}/analytics`)
  await expect(page.getByText('Spent').first()).toBeVisible()
  await expect(page.getByText(/1 expense/)).toBeVisible()
  await bob.context.close()
})

test('only the invited person can use an invitation', async ({ browser, page, request }) => {
  await register(page, 'Cat', 'Moss', uniqueEmail('cat'))
  await createTrip(page, 'Invite-only trip')
  const invited = uniqueEmail('invited')
  await page.getByRole('form', { name: 'Invite someone' }).getByLabel('Email').fill(invited)
  await page.getByRole('button', { name: 'Send invitation' }).click()
  await expect(page.getByRole('list', { name: 'Pending invitations' })).toBeVisible()

  const intruder = await newPerson(browser, 'Ian', 'Poe')
  await intruder.page.goto(await invitationLink(request, invited))
  // The wrong account is told who the invitation was for, and is offered no way to accept it.
  await expect(intruder.page.getByRole('alert')).toContainText(invited)
  await expect(intruder.page.getByRole('button', { name: 'Accept invitation' })).toHaveCount(0)
  await expect(intruder.page.getByRole('heading', { name: 'Invite-only trip' })).toHaveCount(0)
  await intruder.context.close()
})
