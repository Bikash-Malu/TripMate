import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail, membersOf } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { TripAnalytics } from './types'

const setup = () => server.use(
  http.post(`${API}/auth/refresh`, () => ok(session())),
  http.get(`${API}/trips/trip-1`, () => ok(detail())),
  http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail()))),
)
const analytics = (over: Partial<TripAnalytics> = {}): TripAnalytics => ({
  tripId: 'trip-1', currency: 'INR', budget: 1000, spent: 150, remaining: 850, itineraryEstimate: 700, expenseCount: 2, dayCount: 5, memberCount: 2,
  averagePerDay: 30, averagePerPerson: 75,
  byCategory: [{ category: 'Food', spent: 100, allocated: 300 }, { category: 'Activities', spent: 50, allocated: 0 }],
  byDate: [{ date: '2099-03-10', amount: 150 }],
  byPerson: [{ userId: 'u1', name: 'Ann Lee', isMember: true, paid: 100, share: 75 }, { userId: 'u2', name: 'Raj Patel', isMember: false, paid: 50, share: 75 }],
  contributions: { target: 1000, paid: 400, outstanding: 600, peopleCount: 2, paidInFullCount: 1 },
  ...over,
})

describe('analytics page', () => {
  it('shows the key figures, the tables and contribution progress', async () => {
    setup()
    server.use(http.get(`${API}/trips/trip-1/analytics`, () => ok(analytics())))
    renderApp('/trips/trip-1/analytics')
    const figures = await screen.findByRole('region', { name: 'Key figures' })
    expect(within(figures).getByText('Left to spend')).toBeInTheDocument()
    expect(within(figures).getByText(/15% of budget · 2 expenses/)).toBeInTheDocument()
    expect(within(figures).getByText(/Over 5 days/)).toBeInTheDocument()
    const rows = screen.getAllByRole('row').map((r) => r.textContent)
    expect(rows.some((r) => r?.startsWith('Food') && r.includes('₹300'))).toBe(true)
    expect(rows.some((r) => r?.startsWith('Activities') && r.endsWith('—'))).toBe(true)
    expect(screen.getByText(/Raj Patel/)).toHaveTextContent('(left the trip)')
    expect(screen.getByText(/1 of 2 people have paid in full/)).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Contributions paid' })).toHaveAttribute('value', '400')
  })

  it('flags going over budget', async () => {
    setup()
    server.use(http.get(`${API}/trips/trip-1/analytics`, () => ok(analytics({ budget: 100, spent: 130, remaining: -30 }))))
    renderApp('/trips/trip-1/analytics')
    expect(await screen.findByText('Over budget by')).toBeInTheDocument()
    expect(screen.queryByText('Left to spend')).not.toBeInTheDocument()
  })

  it('copes with a trip that has no spending, budget or targets', async () => {
    setup()
    server.use(http.get(`${API}/trips/trip-1/analytics`, () => ok(analytics({
      budget: 0, spent: 0, remaining: 0, itineraryEstimate: 0, expenseCount: 0, averagePerDay: 0, averagePerPerson: 0, byCategory: [], byDate: [], byPerson: [],
      contributions: { target: 0, paid: 0, outstanding: 0, peopleCount: 0, paidInFullCount: 0 } }))))
    renderApp('/trips/trip-1/analytics')
    expect(await screen.findByText('Nothing spent or budgeted yet.')).toBeInTheDocument()
    expect(screen.getByText('No contribution targets have been set.')).toBeInTheDocument()
    expect(screen.getAllByText('No expenses yet.')).toHaveLength(2)
    expect(screen.getByText('0 expenses')).toBeInTheDocument()
  })

  it('offers a retry on a server error', async () => {
    setup()
    let calls = 0
    server.use(http.get(`${API}/trips/trip-1/analytics`, () => { calls++; return calls < 4 ? fail('server_error', 'x', 500) : ok(analytics()) }))
    renderApp('/trips/trip-1/analytics')
    const retry = await screen.findByRole('button', { name: 'Try again' }, { timeout: 8000 })
    await userEvent.setup().click(retry)
    expect(await screen.findByRole('region', { name: 'Key figures' })).toBeInTheDocument()
  }, 20000)
})

describe('trip tools card', () => {
  it('links the trip page to each tool', async () => {
    setup()
    server.use(http.get(`${API}/favorites`, () => ok({ destinations: [], trips: [], maxFavorites: 100 })))
    renderApp('/trips/trip-1')
    const card = (await screen.findByRole('heading', { name: 'Trip tools' })).closest('div')!.parentElement!
    expect(within(card).queryByRole('link', { name: /^Map/ })).not.toBeInTheDocument()
    for (const [name, path] of [['Documents', 'documents'], ['Analytics', 'analytics'], ['Ask AI', 'assistant']])
      expect(within(card).getByRole('link', { name: new RegExp(`^${name}`) })).toHaveAttribute('href', `/trips/trip-1/${path}`)
  })
})
