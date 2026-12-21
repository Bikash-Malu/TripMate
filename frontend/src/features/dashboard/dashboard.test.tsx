import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { DashboardStatistics, DashboardSummary } from './types'

const emptySummary: DashboardSummary = {
  totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0,
  totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [],
  upcomingTravelDates: [], favoriteDestinations: [],
}
const months = Array.from({ length: 12 }, (_, i) => ({ month: `2026-${String(i + 1).padStart(2, '0')}`, trips: 0 }))
const emptyStats: DashboardStatistics = { monthlyTravel: months, budgetDistribution: [], expenseCategories: [], paymentStatus: [] }

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
// Takes plain data (not Response objects, which can only be read once) and answers every request afresh.
const mock = (summary: unknown, stats: unknown, activity: unknown = []) => server.use(
  signedIn(),
  http.get(`${API}/dashboard/summary`, () => ok(summary)),
  http.get(`${API}/dashboard/statistics`, () => ok(stats)),
  http.get(`${API}/dashboard/recent-activity`, () => ok(activity)),
)

describe('dashboard', () => {
  it('shows a loading skeleton first', async () => {
    server.use(signedIn(), http.get(`${API}/dashboard/summary`, async () => new Promise(() => undefined)),
      http.get(`${API}/dashboard/statistics`, () => ok(emptyStats)), http.get(`${API}/dashboard/recent-activity`, () => ok([])))
    renderApp('/dashboard')
    expect(await screen.findByRole('status', { name: 'Loading dashboard' })).toBeInTheDocument()
  })

  it('renders real statistics, per-currency budgets, lists and chart tables', async () => {
    mock(
      {
        ...emptySummary, totalTrips: 4, upcomingTrips: 2, completedTrips: 1, totalTravelers: 7,
        totalPlannedBudget: [{ currency: 'INR', amount: 80000 }, { currency: 'EUR', amount: 900 }],
        upcomingTravelDates: [{ id: 't1', name: 'Goa Getaway', destination: 'Goa', startDate: '2026-12-25', endDate: '2026-12-30', daysUntilStart: 8 }],
      } satisfies DashboardSummary,
      {
        ...emptyStats,
        monthlyTravel: months.map((m, i) => ({ ...m, trips: i === 11 ? 3 : 0 })),
        budgetDistribution: [
          { tripId: 'a', tripName: 'Goa Getaway', currency: 'INR', amount: 50000 },
          { tripId: 'b', tripName: 'Euro trip', currency: 'EUR', amount: 900 },
        ],
        paymentStatus: [{ status: 'Paid', count: 3 }, { status: 'PartiallyPaid', count: 1 }],
      } satisfies DashboardStatistics,
      [{ type: 'trip_created', message: 'Trip "Goa Getaway" was created', occurredAtUtc: new Date().toISOString(), tripId: 't1' }],
    )
    renderApp('/dashboard')

    const figures = await screen.findByRole('region', { name: 'Key figures' })
    expect(within(figures).getByText('Total trips').parentElement?.nextElementSibling).toHaveTextContent('4')
    expect(within(figures).getByText('Travelers').parentElement?.nextElementSibling).toHaveTextContent('7')
    expect(figures).toHaveTextContent(/80,000/) // INR and EUR are shown separately, never summed
    expect(figures).toHaveTextContent(/900/)

    expect(screen.queryByText('No trips yet')).not.toBeInTheDocument()
    expect(screen.getByText('Goa Getaway', { selector: '.font-medium a' })).toHaveAttribute('href', '/trips/t1')
    expect(screen.getByText('in 8d')).toBeInTheDocument()
    expect(screen.getByText('Trip "Goa Getaway" was created')).toBeInTheDocument()

    // Chart data is available as a table, and the currency mix is called out rather than hidden.
    const payment = screen.getByRole('table', { name: 'Payment status' })
    expect(payment).toHaveTextContent('Partially paid')
    expect(screen.getByText(/1 item in other currencies not shown/)).toBeInTheDocument()
  })

  it('shows empty states for a new user', async () => {
    mock(emptySummary, emptyStats)
    renderApp('/dashboard')
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
    expect(screen.getByText('No expenses recorded yet.')).toBeInTheDocument()
    expect(screen.getByText('No contributions tracked yet.')).toBeInTheDocument()
    expect(screen.getByText('No activity yet.')).toBeInTheDocument()
  })

  it('offers the quick actions', async () => {
    mock(emptySummary, emptyStats)
    renderApp('/dashboard')
    for (const name of ['Create New Trip', 'Generate AI Itinerary', 'View My Trips', 'View Favorites'])
      expect(await screen.findByRole('link', { name })).toBeInTheDocument()
  })

  it('shows an error state and recovers on retry', async () => {
    let failing = true
    server.use(
      signedIn(),
      http.get(`${API}/dashboard/summary`, () => failing ? fail('server_error', 'boom', 500) : ok(emptySummary)),
      http.get(`${API}/dashboard/statistics`, () => ok(emptyStats)),
      http.get(`${API}/dashboard/recent-activity`, () => ok([])),
    )
    renderApp('/dashboard')
    expect(await screen.findByText('We could not load your dashboard.', {}, { timeout: 5000 })).toBeInTheDocument()
    failing = false
    await userEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
  })
})

