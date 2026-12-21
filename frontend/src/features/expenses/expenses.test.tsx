import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session, testUser } from '@/tests/server'
import type { Balance, Expense, Expenses, SettlementSummary } from './types'

const ME = testUser.id
const RAJ = 'u2'
const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const dashboard = () => [
  http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
  http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
  http.get(`${API}/dashboard/recent-activity`, () => ok([])),
]

const tripDetail = () => detail({
  members: [
    { userId: ME, name: 'Ann Lee', role: 'TripManager', joinedAtUtc: '2099-01-01T00:00:00Z', isYou: true },
    { userId: RAJ, name: 'Raj Patel', role: 'NormalUser', joinedAtUtc: '2099-01-02T00:00:00Z', isYou: false },
  ],
})
const expense = (over: Partial<Expense> = {}): Expense => ({
  id: 'e1', title: 'Hotel', category: 'Accommodation', amount: 9000, paidOn: '2099-03-10', paidById: ME, paidByName: 'Ann Lee', note: null,
  recordedByName: 'Ann Lee', canEdit: true,
  shares: [{ userId: ME, name: 'Ann Lee', amount: 4500 }, { userId: RAJ, name: 'Raj Patel', amount: 4500 }], ...over,
})
const expenses = (items: Expense[] = [], over: Partial<Expenses> = {}): Expenses => ({
  tripId: 'trip-1', currency: 'INR', total: items.reduce((s, e) => s + e.amount, 0), expenses: items, byCategory: [], isOpen: true, ...over,
})
const bal = (over: Partial<Balance> & Pick<Balance, 'userId' | 'name'>): Balance => ({ isYou: false, isMember: true, paid: 0, owed: 0, net: 0, ...over })
const settlement = (over: Partial<SettlementSummary> = {}): SettlementSummary => ({
  tripId: 'trip-1', currency: 'INR', balances: [bal({ userId: ME, name: 'Ann Lee', isYou: true }), bal({ userId: RAJ, name: 'Raj Patel' })],
  transfers: [], settlements: [], isSettled: true, isOpen: true, ...over,
})
const owing = () => settlement({
  balances: [bal({ userId: ME, name: 'Ann Lee', isYou: true, net: 4500 }), bal({ userId: RAJ, name: 'Raj Patel', net: -4500 })],
  transfers: [{ fromUserId: RAJ, fromName: 'Raj Patel', toUserId: ME, toName: 'Ann Lee', amount: 4500 }], isSettled: false,
})

function load(e: Expenses, s: SettlementSummary) {
  server.use(signedIn(), ...dashboard(),
    http.get(`${API}/trips/trip-1`, () => ok(tripDetail())),
    http.get(`${API}/trips/trip-1/expenses`, () => ok(e)),
    http.get(`${API}/trips/trip-1/settlement`, () => ok(s)))
}

describe('trip page link', () => {
  it('links to expenses', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => ok(tripDetail())),
      http.get(`${API}/trips/trip-1/members`, () => ok({ members: tripDetail().members, invitations: [], canManage: true, maxMembers: 50 })))
    renderApp('/trips/trip-1')
    expect(await screen.findByRole('link', { name: 'Open expenses & settlement' })).toHaveAttribute('href', '/trips/trip-1/expenses')
  })
})

describe('expenses', () => {
  it('lists expenses with who paid and how they were split', async () => {
    load(expenses([expense()], { byCategory: [{ category: 'Accommodation', spent: 9000, allocated: 8000 }, { category: 'Food', spent: 0, allocated: 3000 }] }), settlement())
    renderApp('/trips/trip-1/expenses')
    const list = await screen.findByRole('list', { name: 'Expenses' })
    expect(within(list).getByText('Hotel')).toBeInTheDocument()
    expect(within(list).getByText(/paid by Ann Lee/)).toBeInTheDocument()
    expect(within(list).getByText(/Split: Ann Lee ₹4,500, Raj Patel ₹4,500/)).toBeInTheDocument()
    const cats = screen.getByRole('list', { name: 'Spending by category' })
    expect(within(cats).getByText(/₹9,000 of ₹8,000 · over budget/)).toBeInTheDocument()
    expect(within(cats).getByText(/₹0 of ₹3,000/)).toBeInTheDocument()
  })

  it('adds an expense split equally between the chosen people', async () => {
    let body: Record<string, unknown> | undefined
    load(expenses(), settlement())
    server.use(http.post(`${API}/trips/trip-1/expenses`, async ({ request }) => { body = (await request.json()) as Record<string, unknown>; return ok(expenses([expense()])) }))
    renderApp('/trips/trip-1/expenses')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Add expense/ }))
    await user.type(screen.getByLabelText('What was it for?'), 'Dinner')
    await user.type(screen.getByLabelText('Amount'), '900')
    expect(screen.getByText('About 450.00 each.')).toBeInTheDocument()
    await user.click(screen.getByRole('checkbox', { name: 'Raj Patel' })) // leave Raj out
    expect(screen.getByText('About 900.00 each.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Add expense' }))
    expect(await screen.findByText('Expense added.')).toBeInTheDocument()
    expect(body).toMatchObject({ title: 'Dinner', category: 'Food', amount: 900, paidById: ME, splitMode: 'Equal', participants: [{ userId: ME }] })
  })

  it('checks that exact amounts add up before sending', async () => {
    let calls = 0
    load(expenses(), settlement())
    server.use(http.post(`${API}/trips/trip-1/expenses`, async () => { calls++; return ok(expenses([expense()])) }))
    renderApp('/trips/trip-1/expenses')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Add expense/ }))
    await user.type(screen.getByLabelText('What was it for?'), 'Taxi')
    await user.type(screen.getByLabelText('Amount'), '100')
    await user.click(screen.getByLabelText('Exact amounts'))
    await user.type(screen.getByLabelText('Amount for Ann Lee'), '70')
    await user.type(screen.getByLabelText('Amount for Raj Patel'), '20')
    expect(screen.getByRole('alert')).toHaveTextContent('add up to 90.00, not 100.00')
    expect(screen.getByRole('button', { name: 'Add expense' })).toBeDisabled()
    await user.clear(screen.getByLabelText('Amount for Raj Patel')); await user.type(screen.getByLabelText('Amount for Raj Patel'), '30')
    await user.click(screen.getByRole('button', { name: 'Add expense' }))
    await waitFor(() => expect(calls).toBe(1))
  })

  it('shows the server’s reason when an expense is refused', async () => {
    load(expenses(), settlement())
    server.use(http.post(`${API}/trips/trip-1/expenses`, () => fail('business_rule_violation', 'Everyone in the split must be a member of the trip.', 422)))
    renderApp('/trips/trip-1/expenses')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Add expense/ }))
    await user.type(screen.getByLabelText('What was it for?'), 'x')
    await user.type(screen.getByLabelText('Amount'), '10')
    await user.click(screen.getByRole('button', { name: 'Add expense' }))
    expect(await screen.findByText('Everyone in the split must be a member of the trip.')).toBeInTheDocument()
  })

  it('edits and deletes an expense', async () => {
    let put: Record<string, unknown> | undefined
    let deleted = false
    load(expenses([expense()]), settlement())
    server.use(
      http.put(`${API}/trips/trip-1/expenses/e1`, async ({ request }) => { put = (await request.json()) as Record<string, unknown>; return ok(expenses([expense({ title: 'Hotel (2 nights)' })])) }),
      http.delete(`${API}/trips/trip-1/expenses/e1`, () => { deleted = true; return ok(expenses()) }))
    renderApp('/trips/trip-1/expenses')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Edit Hotel' }))
    const title = screen.getByLabelText('What was it for?')
    expect(title).toHaveValue('Hotel')
    await user.clear(title); await user.type(title, 'Hotel (2 nights)')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText('Expense updated.')).toBeInTheDocument()
    expect(put).toMatchObject({ title: 'Hotel (2 nights)', amount: 9000 })
    await user.click(await screen.findByRole('button', { name: 'Delete Hotel (2 nights)' }))
    expect(await screen.findByText('Expense removed.')).toBeInTheDocument()
    expect(deleted).toBe(true)
  })

  it('offers no editing of someone else’s expense', async () => {
    load(expenses([expense({ canEdit: false })]), settlement())
    renderApp('/trips/trip-1/expenses')
    await screen.findByRole('list', { name: 'Expenses' })
    expect(screen.queryByRole('button', { name: /Edit Hotel|Delete Hotel/ })).not.toBeInTheDocument()
  })

  it('hides every change control when the trip is closed', async () => {
    load(expenses([expense({ canEdit: false })], { isOpen: false }), settlement({ isOpen: false, isSettled: false, transfers: owing().transfers }))
    renderApp('/trips/trip-1/expenses')
    await screen.findByRole('list', { name: 'Expenses' })
    expect(screen.queryByRole('button', { name: /Add expense|Record payment/ })).not.toBeInTheDocument()
  })

  it('shows a friendly message for a trip that is missing or not yours', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => fail('not_found', 'x', 404)),
      http.get(`${API}/trips/trip-1/expenses`, () => fail('not_found', 'x', 404)),
      http.get(`${API}/trips/trip-1/settlement`, () => fail('not_found', 'x', 404)))
    renderApp('/trips/trip-1/expenses')
    expect(await screen.findByText(/couldn't find this trip/)).toBeInTheDocument()
  })
})

describe('settling up', () => {
  it('shows who owes what and suggests payments', async () => {
    load(expenses([expense()]), owing())
    renderApp('/trips/trip-1/expenses')
    const balances = await screen.findByRole('list', { name: 'Balances' })
    expect(within(balances).getByText('is owed ₹4,500')).toBeInTheDocument()
    expect(within(balances).getByText('owes ₹4,500')).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'Suggested payments' })).getByText(/Raj Patel pays Ann Lee/)).toBeInTheDocument()
  })

  it('says so when everyone is square', async () => {
    load(expenses(), settlement())
    renderApp('/trips/trip-1/expenses')
    expect(await screen.findByText('Everyone is square.')).toBeInTheDocument()
    expect(screen.queryByRole('list', { name: 'Suggested payments' })).not.toBeInTheDocument()
  })

  it('records a payment, pre-filled with the suggested amount', async () => {
    let body: Record<string, unknown> | undefined
    load(expenses([expense()]), owing())
    server.use(http.post(`${API}/trips/trip-1/settlement/payments`, async ({ request }) => {
      body = (await request.json()) as Record<string, unknown>
      return ok(settlement({ settlements: [{ id: 's1', fromUserId: RAJ, fromName: 'Raj Patel', toUserId: ME, toName: 'Ann Lee', amount: 4500, paidOn: '2099-03-12', note: null, recordedByName: 'Ann Lee', canVoid: true }] }))
    }))
    renderApp('/trips/trip-1/expenses')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Record payment from Raj Patel to Ann Lee' }))
    expect(screen.getByLabelText('Amount paid')).toHaveValue(4500)
    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByText('Payment recorded.')).toBeInTheDocument()
    expect(body).toMatchObject({ fromUserId: RAJ, toUserId: ME, amount: 4500 })
    expect(await screen.findByText('Everyone is square.')).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'Recorded payments' })).getByText(/Raj Patel paid Ann Lee/)).toBeInTheDocument()
  })

  it('removes a recorded payment', async () => {
    let removed = false
    const s = settlement({ settlements: [{ id: 's1', fromUserId: RAJ, fromName: 'Raj Patel', toUserId: ME, toName: 'Ann Lee', amount: 100, paidOn: '2099-03-12', note: null, recordedByName: 'Ann Lee', canVoid: true }] })
    load(expenses(), s)
    server.use(http.delete(`${API}/trips/trip-1/settlement/payments/s1`, () => { removed = true; return ok(settlement()) }))
    renderApp('/trips/trip-1/expenses')
    await userEvent.setup().click(await screen.findByRole('button', { name: /Remove payment of ₹100 from Raj Patel to Ann Lee/ }))
    expect(await screen.findByText('Payment removed.')).toBeInTheDocument()
    expect(removed).toBe(true)
  })

  it('marks people who left the trip', async () => {
    load(expenses([expense()]), settlement({ isSettled: false, balances: [bal({ userId: ME, name: 'Ann Lee', isYou: true, net: 50 }), bal({ userId: RAJ, name: 'Raj Patel', isMember: false, net: -50 })],
      transfers: [{ fromUserId: RAJ, fromName: 'Raj Patel', toUserId: ME, toName: 'Ann Lee', amount: 50 }] }))
    renderApp('/trips/trip-1/expenses')
    expect(await screen.findByText(/left the trip/)).toBeInTheDocument()
  })
})
