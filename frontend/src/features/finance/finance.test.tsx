import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { Budget, Contribution, Contributions } from './types'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const dashboard = () => [
  http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
  http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
  http.get(`${API}/dashboard/recent-activity`, () => ok([])),
]

const budget = (over: Partial<Budget> = {}): Budget => ({
  tripId: 'trip-1', currency: 'INR', totalBudget: 40000, allocated: 0, unallocated: 40000, allocations: [], canManage: true, ...over,
})
const member = (over: Partial<Contribution> & Pick<Contribution, 'userId' | 'name'>): Contribution => ({
  isYou: false, isSet: true, target: 20000, paid: 0, outstanding: 20000, status: 'Pending', payments: [], ...over,
})
const contributions = (members: Contribution[], over: Partial<Contributions> = {}): Contributions => ({
  tripId: 'trip-1', currency: 'INR', totalBudget: 40000, members,
  totalTarget: members.reduce((s, m) => s + m.target, 0), totalPaid: members.reduce((s, m) => s + m.paid, 0),
  totalOutstanding: members.reduce((s, m) => s + m.outstanding, 0), isOpen: true, canManage: true, ...over,
})
const ann = (over: Partial<Contribution> = {}) => member({ userId: 'u1', name: 'Ann Lee', isYou: true, ...over })
const raj = (over: Partial<Contribution> = {}) => member({ userId: 'u2', name: 'Raj Patel', ...over })

function load(b: Budget, c: Contributions) {
  server.use(signedIn(), ...dashboard(),
    http.get(`${API}/trips/trip-1`, () => ok(detail())),
    http.get(`${API}/trips/trip-1/budget`, () => ok(b)),
    http.get(`${API}/trips/trip-1/contributions`, () => ok(c)))
}

describe('trip page link', () => {
  it('links to the budget page', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => ok(detail())),
      http.get(`${API}/trips/trip-1/members`, () => ok({ members: detail().members, invitations: [], canManage: true, maxMembers: 50 })))
    renderApp('/trips/trip-1')
    expect(await screen.findByRole('link', { name: 'Open budget & payments' })).toHaveAttribute('href', '/trips/trip-1/budget')
  })
})

describe('budget', () => {
  it('shows the breakdown with amounts and shares', async () => {
    load(budget({ allocated: 15000, unallocated: 25000, allocations: [
      { category: 'Accommodation', amount: 10000, percentOfBudget: 25 }, { category: 'Food', amount: 5000, percentOfBudget: 12.5 }] }),
    contributions([ann(), raj()]))
    renderApp('/trips/trip-1/budget')
    const list = await screen.findByRole('list', { name: 'Budget breakdown' })
    expect(within(list).getByText(/₹10,000 · 25%/)).toBeInTheDocument()
    expect(within(list).getByText(/₹5,000 · 12.5%/)).toBeInTheDocument()
    expect(screen.getByText('Not yet allocated').nextSibling).toHaveTextContent('₹25,000')
  })

  it('saves a breakdown and warns when it is over the budget', async () => {
    let body: { allocations: unknown } | undefined
    load(budget(), contributions([ann()]))
    server.use(http.put(`${API}/trips/trip-1/budget`, async ({ request }) => {
      body = (await request.json()) as { allocations: unknown }
      return ok(budget({ allocated: 12000, unallocated: 28000, allocations: [{ category: 'Food', amount: 12000, percentOfBudget: 30 }] }))
    }))
    renderApp('/trips/trip-1/budget')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Set breakdown' }))
    const food = screen.getByLabelText('Food')
    await user.type(food, '50000')
    expect(screen.getByRole('alert')).toHaveTextContent('more than the trip budget')
    expect(screen.getByRole('button', { name: 'Save breakdown' })).toBeDisabled()
    await user.clear(food); await user.type(food, '12000')
    await user.click(screen.getByRole('button', { name: 'Save breakdown' }))
    expect(await screen.findByText('Budget breakdown saved.')).toBeInTheDocument()
    expect(body).toEqual({ allocations: [{ category: 'Food', amount: 12000 }] })
    expect(await screen.findByRole('list', { name: 'Budget breakdown' })).toBeInTheDocument()
  })

  it('offers no editing to a regular member', async () => {
    load(budget({ canManage: false }), contributions([ann()], { canManage: false }))
    renderApp('/trips/trip-1/budget')
    await screen.findByText('Trip budget')
    expect(screen.queryByRole('button', { name: 'Set breakdown' })).not.toBeInTheDocument()
  })
})

describe('contributions', () => {
  it('shows totals, status and what each person has paid', async () => {
    load(budget(), contributions([
      ann({ paid: 20000, outstanding: 0, status: 'Paid', payments: [{ id: 'p1', amount: 20000, paidOn: '2099-01-05', note: 'UPI', recordedByName: 'Ann Lee', recordedAtUtc: '2099-01-05T00:00:00Z' }] }),
      raj({ paid: 5000, outstanding: 15000, status: 'PartiallyPaid' }),
      member({ userId: 'u3', name: 'Sam Roy', isSet: false, target: 0, outstanding: 0, status: 'NotSet' }),
    ]))
    renderApp('/trips/trip-1/budget')
    const list = await screen.findByRole('list', { name: 'Member contributions' })
    expect(within(list).getByText('Paid')).toBeInTheDocument()
    expect(within(list).getByText('Partly paid')).toBeInTheDocument()
    expect(within(list).getByText('Not set')).toBeInTheDocument()
    expect(within(list).getByText(/₹5,000 of ₹20,000 paid · ₹15,000 to go/)).toBeInTheDocument()
    expect(within(list).getByText(/on .*· UPI/)).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Collected' })).toHaveAttribute('aria-valuenow', '63')
  })

  it('splits the budget equally', async () => {
    let called = false
    load(budget(), contributions([ann({ isSet: false, target: 0, outstanding: 0, status: 'NotSet' })]))
    server.use(http.post(`${API}/trips/trip-1/contributions/split-equally`, () => { called = true; return ok(contributions([ann({ target: 40000, outstanding: 40000 })])) }))
    renderApp('/trips/trip-1/budget')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Split budget equally' }))
    expect(await screen.findByText('Budget split equally.')).toBeInTheDocument()
    expect(called).toBe(true)
    expect(await screen.findByText(/₹0 of ₹40,000 paid/)).toBeInTheDocument()
  })

  it('records a payment, pre-filling what is outstanding', async () => {
    let body: unknown
    load(budget(), contributions([ann(), raj()]))
    server.use(http.post(`${API}/trips/trip-1/contributions/u1/payments`, async ({ request }) => {
      body = await request.json()
      return ok(contributions([ann({ paid: 5000, outstanding: 15000, status: 'PartiallyPaid' }), raj()]))
    }))
    renderApp('/trips/trip-1/budget')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Record payment for Ann Lee' }))
    const amount = screen.getByLabelText('Amount')
    expect(amount).toHaveValue(20000)
    await user.clear(amount); await user.type(amount, '5000')
    await user.type(screen.getByLabelText('Note (optional)'), 'UPI')
    await user.click(screen.getByRole('button', { name: 'Save payment' }))
    expect(await screen.findByText('Payment recorded.')).toBeInTheDocument()
    expect(body).toMatchObject({ amount: 5000, note: 'UPI' })
    expect((body as { paidOn: string }).paidOn).toMatch(/^\d{4}-\d{2}-\d{2}$/)
    expect(await screen.findByText('Partly paid')).toBeInTheDocument()
  })

  it('shows the server’s reason when a payment is refused', async () => {
    load(budget(), contributions([ann()]))
    server.use(http.post(`${API}/trips/trip-1/contributions/u1/payments`, () => fail('business_rule_violation', 'Only 20000 is still outstanding, so a larger payment cannot be recorded.', 422)))
    renderApp('/trips/trip-1/budget')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Record payment for Ann Lee' }))
    await user.click(screen.getByRole('button', { name: 'Save payment' }))
    expect(await screen.findByText(/still outstanding/)).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Record payment for Ann Lee' })).toBeInTheDocument() // stays open to correct
  })

  it('lets a regular member pay only for themselves', async () => {
    load(budget({ canManage: false }), contributions([ann(), raj()], { canManage: false }))
    renderApp('/trips/trip-1/budget')
    await screen.findByRole('list', { name: 'Member contributions' })
    expect(screen.getByRole('button', { name: 'Record payment for Ann Lee' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Record payment for Raj Patel' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Split budget equally' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Set contribution/ })).not.toBeInTheDocument()
  })

  it('sets a member’s contribution', async () => {
    let body: unknown
    load(budget(), contributions([ann(), raj({ isSet: false, target: 0, outstanding: 0, status: 'NotSet' })]))
    server.use(http.put(`${API}/trips/trip-1/contributions/u2`, async ({ request }) => { body = await request.json(); return ok(contributions([ann(), raj({ target: 12000, outstanding: 12000 })])) }))
    renderApp('/trips/trip-1/budget')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Set contribution for Raj Patel' }))
    await user.type(screen.getByLabelText('Contribution'), '12000')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText(/Raj Patel's contribution saved/)).toBeInTheDocument()
    expect(body).toEqual({ target: 12000 })
  })

  it('removes a payment', async () => {
    let removed = false
    const pay = { id: 'p1', amount: 500, paidOn: '2099-01-05', note: null, recordedByName: 'Ann Lee', recordedAtUtc: '2099-01-05T00:00:00Z' }
    load(budget(), contributions([ann({ paid: 500, outstanding: 19500, status: 'PartiallyPaid', payments: [pay] })]))
    server.use(http.delete(`${API}/trips/trip-1/contributions/u1/payments/p1`, () => { removed = true; return ok(contributions([ann()])) }))
    renderApp('/trips/trip-1/budget')
    await userEvent.setup().click(await screen.findByRole('button', { name: /Remove payment of ₹500 for Ann Lee/ }))
    expect(await screen.findByText('Payment removed.')).toBeInTheDocument()
    expect(removed).toBe(true)
    await waitFor(() => expect(screen.queryByRole('list', { name: 'Payments by Ann Lee' })).not.toBeInTheDocument())
  })

  it('hides every change control when the trip is closed', async () => {
    load(budget({ canManage: false }), contributions([ann({ paid: 500, outstanding: 19500, status: 'PartiallyPaid', payments: [{ id: 'p1', amount: 500, paidOn: '2099-01-05', note: null, recordedByName: 'Ann Lee', recordedAtUtc: '2099-01-05T00:00:00Z' }] })],
      { isOpen: false, canManage: false }))
    renderApp('/trips/trip-1/budget')
    await screen.findByRole('list', { name: 'Member contributions' })
    expect(screen.queryByRole('button', { name: /Record payment|Remove payment|Split budget/ })).not.toBeInTheDocument()
  })

  it('shows a friendly message for a trip that is missing or not yours', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => fail('not_found', 'x', 404)),
      http.get(`${API}/trips/trip-1/budget`, () => fail('not_found', 'x', 404)),
      http.get(`${API}/trips/trip-1/contributions`, () => fail('not_found', 'x', 404)))
    renderApp('/trips/trip-1/budget')
    expect(await screen.findByText(/couldn't find this trip/)).toBeInTheDocument()
  })
})
