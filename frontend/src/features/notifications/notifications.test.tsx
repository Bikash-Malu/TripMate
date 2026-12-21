import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { page } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { AppNotification, MyInvitation, NotificationList } from './types'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const note = (over: Partial<AppNotification> = {}): AppNotification => ({
  id: 'n1', type: 'member_joined', message: 'Raj Patel joined "Goa Getaway"', tripId: 'trip-1', tripName: 'Goa Getaway',
  createdAtUtc: new Date().toISOString(), isRead: false, ...over,
})
const list = (items: AppNotification[], over: Partial<NotificationList> = {}): NotificationList => ({
  items, page: 1, pageSize: 15, totalCount: items.length, unreadCount: items.filter((n) => !n.isRead).length, ...over,
})
const invite = (over: Partial<MyInvitation> = {}): MyInvitation => ({
  id: 'inv-1', tripName: 'Lisbon Long Weekend', destination: 'Lisbon, Portugal', startDate: '2099-05-01', endDate: '2099-05-04',
  invitedByName: 'Ann Lee', role: 'NormalUser', expiresAtUtc: '2099-05-08T00:00:00Z', ...over,
})
const noInvites = () => http.get(`${API}/invitations`, () => ok([]))

describe('notification bell', () => {
  it('shows how many are unread', async () => {
    server.use(signedIn(), http.get(`${API}/notifications/unread-count`, () => ok({ count: 3 })),
      http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
      http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
      http.get(`${API}/dashboard/recent-activity`, () => ok([])))
    renderApp('/dashboard')
    const bell = await screen.findByRole('link', { name: 'Notifications, 3 unread' })
    expect(bell).toHaveAttribute('href', '/notifications')
    expect(bell).toHaveTextContent('3')
  })

  it('has no badge when everything is read', async () => {
    server.use(signedIn(), http.get(`${API}/trips`, () => ok(page([]))))
    renderApp('/trips')
    const bells = await screen.findAllByRole('link', { name: 'Notifications' })
    for (const bell of bells) expect(bell).not.toHaveTextContent(/\d/)
    expect(screen.queryByRole('link', { name: /unread/ })).not.toBeInTheDocument()
  })
})

describe('notifications page', () => {
  it('lists notifications, unread first marked, with a link to the trip', async () => {
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, () => ok(list([note(), note({ id: 'n2', message: 'Ann cancelled "Goa"', isRead: true, tripId: null, tripName: null })]))))
    renderApp('/notifications')
    const items = await screen.findByRole('list', { name: 'Notifications' })
    expect(within(items).getByText(/Unread:/)).toBeInTheDocument()
    expect(within(items).getAllByText(/Unread:/)).toHaveLength(1)
    expect(within(items).getByRole('link', { name: 'Open Goa Getaway' })).toHaveAttribute('href', '/trips/trip-1')
    expect(within(items).getAllByRole('link')).toHaveLength(1) // the notification about a gone trip has no link
    expect(screen.getByRole('button', { name: /Unread \(1\)/ })).toBeInTheDocument()
  })

  it('explains when there is nothing', async () => {
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, () => ok(list([]))))
    renderApp('/notifications')
    expect(await screen.findByText('No notifications yet')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Mark all as read/ })).toBeDisabled()
  })

  it('asks the server for unread only when filtered', async () => {
    const seen: (string | null)[] = []
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, ({ request }) => { seen.push(new URL(request.url).searchParams.get('unreadOnly')); return ok(list([note()])) }))
    renderApp('/notifications')
    await screen.findByRole('list', { name: 'Notifications' })
    await userEvent.setup().click(screen.getByRole('button', { name: /Unread/ }))
    await waitFor(() => expect(seen.at(-1)).toBe('true'))
    expect(seen[0]).toBe('false')
  })

  it('marks one as read, all as read, and dismisses', async () => {
    const calls: string[] = []
    let items = [note(), note({ id: 'n2', message: 'Second' })]
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, () => ok(list(items))),
      http.post(`${API}/notifications/n1/read`, () => { calls.push('read n1'); items = items.map((n) => (n.id === 'n1' ? { ...n, isRead: true } : n)); return new Response(null, { status: 204 }) }),
      http.post(`${API}/notifications/read-all`, () => { calls.push('read-all'); items = items.map((n) => ({ ...n, isRead: true })); return new Response(null, { status: 204 }) }),
      http.delete(`${API}/notifications/n2`, () => { calls.push('delete n2'); items = items.filter((n) => n.id !== 'n2'); return new Response(null, { status: 204 }) }))
    renderApp('/notifications')
    const user = userEvent.setup()
    await screen.findByRole('list', { name: 'Notifications' })
    await user.click(screen.getAllByRole('button', { name: 'Mark as read' })[0]!)
    await waitFor(() => expect(screen.getAllByText(/Unread:/)).toHaveLength(1))
    await user.click(screen.getByRole('button', { name: /Mark all as read/ }))
    expect(await screen.findByText('All marked as read.')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText(/Unread:/)).not.toBeInTheDocument())
    await user.click(screen.getAllByRole('button', { name: 'Dismiss notification' })[1]!)
    await waitFor(() => expect(screen.queryByText('Second')).not.toBeInTheDocument())
    expect(calls).toEqual(['read n1', 'read-all', 'delete n2'])
  })

  it('marks a notification read when its trip link is followed', async () => {
    let read = false
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, () => ok(list([note()]))),
      http.post(`${API}/notifications/n1/read`, () => { read = true; return new Response(null, { status: 204 }) }),
      http.get(`${API}/trips/trip-1`, () => fail('not_found', 'x', 404)))
    renderApp('/notifications')
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Open Goa Getaway' }))
    await waitFor(() => expect(read).toBe(true))
  })

  it('pages through the list', async () => {
    const pages: string[] = []
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, ({ request }) => {
      const p = Number(new URL(request.url).searchParams.get('page') ?? 1); pages.push(String(p))
      return ok(list([note({ id: `n${p}`, message: `On page ${p}` })], { page: p, totalCount: 30 }))
    }))
    renderApp('/notifications')
    const user = userEvent.setup()
    await screen.findByText('On page 1')
    expect(screen.getByText('Page 1 of 2')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: /Next/ }))
    expect(await screen.findByText('On page 2')).toBeInTheDocument()
    expect(pages).toContain('2')
  })

  it('offers a retry when loading fails', async () => {
    server.use(signedIn(), noInvites(), http.get(`${API}/notifications`, () => fail('server_error', 'x', 500)))
    renderApp('/notifications')
    expect(await screen.findByRole('button', { name: 'Try again' }, { timeout: 8000 })).toBeInTheDocument()
  }, 20000)
})

describe('invitations inside the app', () => {
  it('shows pending invitations and accepts one, opening the trip', async () => {
    let accepted = false
    server.use(signedIn(), http.get(`${API}/notifications`, () => ok(list([]))),
      http.get(`${API}/invitations`, () => ok(accepted ? [] : [invite()])),
      http.post(`${API}/invitations/inv-1/accept`, () => { accepted = true; return ok({ tripId: 'trip-9', tripName: 'Lisbon Long Weekend' }) }),
      http.get(`${API}/trips/trip-9`, () => fail('not_found', 'x', 404)))
    const router = renderApp('/notifications')
    const user = userEvent.setup()
    const inv = await screen.findByRole('list', { name: 'Invitations for you' })
    expect(within(inv).getByText('Lisbon Long Weekend')).toBeInTheDocument()
    expect(within(inv).getByText(/Ann Lee invited you as a Member/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Accept invitation to Lisbon Long Weekend' }))
    expect(await screen.findByText('You joined Lisbon Long Weekend.')).toBeInTheDocument()
    await waitFor(() => expect(router.state.location.pathname).toBe('/trips/trip-9'))
  })

  it('declines an invitation', async () => {
    let declined = false
    server.use(signedIn(), http.get(`${API}/notifications`, () => ok(list([]))),
      http.get(`${API}/invitations`, () => ok(declined ? [] : [invite()])),
      http.post(`${API}/invitations/inv-1/decline`, () => { declined = true; return new Response(null, { status: 204 }) }))
    renderApp('/notifications')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Decline invitation to Lisbon Long Weekend' }))
    expect(await screen.findByText('Invitation declined.')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('list', { name: 'Invitations for you' })).not.toBeInTheDocument())
  })
})
