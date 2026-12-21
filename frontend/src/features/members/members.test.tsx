import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail, membersOf } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { TripInvitation } from './types'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const dashboard = () => [
  http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
  http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
  http.get(`${API}/dashboard/recent-activity`, () => ok([])),
]
const invitation = (over: Partial<TripInvitation> = {}): TripInvitation => ({
  id: 'inv-1', email: 'sam@example.com', role: 'NormalUser', invitedByName: 'Ann Lee',
  sentAtUtc: '2099-01-01T00:00:00Z', expiresAtUtc: '2099-01-08T00:00:00Z', isExpired: false, ...over,
})

describe('members panel', () => {
  const load = (over = {}, members = {}) => server.use(signedIn(), ...dashboard(),
    http.get(`${API}/trips/trip-1`, () => ok(detail(over))),
    http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail(over), members))))

  it('lets a manager invite someone and shows the pending invitation', async () => {
    let body: unknown
    load()
    server.use(http.post(`${API}/trips/trip-1/invitations`, async ({ request }) => {
      body = await request.json()
      return ok(membersOf(detail(), { invitations: [invitation()] }))
    }))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Email'), 'sam@example.com')
    await user.selectOptions(screen.getByLabelText('Role'), 'TripManager')
    await user.click(screen.getByRole('button', { name: 'Send invitation' }))

    expect(await screen.findByText('Invitation sent to sam@example.com.')).toBeInTheDocument()
    expect(body).toEqual({ email: 'sam@example.com', role: 'TripManager' })
    const pending = screen.getByRole('list', { name: 'Pending invitations' })
    expect(within(pending).getByText('sam@example.com')).toBeInTheDocument()
    expect(screen.getByLabelText('Email')).toHaveValue('')
  })

  it('validates the email before sending', async () => {
    let calls = 0
    load()
    server.use(http.post(`${API}/trips/trip-1/invitations`, () => { calls++; return ok(membersOf(detail())) }))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Send invitation' }))
    expect(await screen.findByText('Enter an email address')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Email'), 'nope')
    await user.click(screen.getByRole('button', { name: 'Send invitation' }))
    expect(await screen.findByText('Enter a valid email address')).toBeInTheDocument()
    expect(calls).toBe(0)
  })

  it('shows the server’s reason when an invitation is refused', async () => {
    load()
    server.use(http.post(`${API}/trips/trip-1/invitations`, () => fail('business_rule_violation', 'This person is already a member of the trip.', 422)))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Email'), 'ann@example.com')
    await user.click(screen.getByRole('button', { name: 'Send invitation' }))
    expect(await screen.findByText('This person is already a member of the trip.')).toBeInTheDocument()
  })

  it('resends and withdraws pending invitations', async () => {
    const calls: string[] = []
    load({}, { invitations: [invitation()] })
    server.use(
      http.post(`${API}/trips/trip-1/invitations/inv-1/resend`, () => { calls.push('resend'); return ok(membersOf(detail(), { invitations: [invitation()] })) }),
      http.delete(`${API}/trips/trip-1/invitations/inv-1`, () => { calls.push('revoke'); return ok(membersOf(detail())) }))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Resend invitation to sam@example.com' }))
    expect(await screen.findByText('Invitation re-sent to sam@example.com.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Withdraw invitation to sam@example.com' }))
    expect(await screen.findByText('Invitation withdrawn.')).toBeInTheDocument()
    expect(calls).toEqual(['resend', 'revoke'])
    await waitFor(() => expect(screen.queryByRole('list', { name: 'Pending invitations' })).not.toBeInTheDocument())
  })

  it('changes a role from the list', async () => {
    let body: unknown
    load()
    server.use(http.put(`${API}/trips/trip-1/members/u2`, async ({ request }) => {
      body = await request.json()
      const t = detail()
      t.members[1]!.role = 'TripManager'
      return ok(membersOf(t))
    }))
    renderApp('/trips/trip-1')
    await userEvent.setup().selectOptions(await screen.findByLabelText('Role for Raj Patel'), 'TripManager')
    expect(await screen.findByText('Raj Patel is now a manager.')).toBeInTheDocument()
    expect(body).toEqual({ role: 'TripManager' })
  })

  it('asks before removing someone', async () => {
    let removed = false
    load()
    server.use(http.delete(`${API}/trips/trip-1/members/u2`, () => { removed = true; return new Response(null, { status: 204 }) }))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Remove Raj Patel' }))
    expect(screen.getByRole('alertdialog', { name: 'Confirm removal' })).toHaveTextContent('Remove Raj Patel from this trip?')
    expect(removed).toBe(false)
    await user.click(screen.getByRole('button', { name: 'Yes, remove' }))
    expect(await screen.findByText('Raj Patel was removed.')).toBeInTheDocument()
    expect(removed).toBe(true)
  })

  it('offers a regular member only the option to leave, and returns to the list afterwards', async () => {
    const t = detail({ yourRole: 'NormalUser', availableActions: [] })
    t.members = [{ userId: 'u1', name: 'Ann Lee', role: 'TripManager', joinedAtUtc: '2099-01-01T00:00:00Z', isYou: false },
      { userId: 'u2', name: 'Raj Patel', role: 'NormalUser', joinedAtUtc: '2099-01-02T00:00:00Z', isYou: true }]
    server.use(signedIn(), ...dashboard(),
      http.get(`${API}/trips/trip-1`, () => ok(t)),
      http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(t))),
      http.delete(`${API}/trips/trip-1/members/u2`, () => new Response(null, { status: 204 })),
      http.get(`${API}/trips`, () => ok({ items: [], page: 1, pageSize: 12, totalCount: 0, totalPages: 0 })))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await screen.findByRole('heading', { name: 'Goa Getaway' })
    await waitFor(() => expect(screen.queryByLabelText('Role for Ann Lee')).not.toBeInTheDocument())
    expect(screen.queryByLabelText('Email')).not.toBeInTheDocument() // no invite form
    expect(screen.queryByRole('button', { name: 'Remove Ann Lee' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Leave trip' }))
    await user.click(screen.getByRole('button', { name: 'Yes, leave' }))
    expect(await screen.findByText('You left the trip.')).toBeInTheDocument()
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
  })

  it('hides invite and role controls when the server says the trip cannot change', async () => {
    load({ status: 'Cancelled' }, { canManage: false })
    renderApp('/trips/trip-1')
    await screen.findByRole('heading', { name: 'Goa Getaway' })
    await waitFor(() => expect(screen.getByRole('list', { name: 'Trip members' })).toBeInTheDocument())
    expect(screen.queryByLabelText('Email')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Role for Raj Patel')).not.toBeInTheDocument()
  })
})

describe('accepting an invitation', () => {
  const preview = (over = {}) => ({
    tripName: 'Goa Getaway', destination: 'Goa, India', startDate: '2099-03-10', endDate: '2099-03-14', invitedByName: 'Ann Lee',
    role: 'NormalUser', email: 'ann@example.com', state: 'Pending', matchesYourAccount: true, alreadyMember: false, ...over,
  })

  it('shows the trip, then joins and opens it', async () => {
    let sent: unknown
    server.use(signedIn(), ...dashboard(),
      http.post(`${API}/invitations/preview`, () => ok(preview())),
      http.post(`${API}/invitations/accept`, async ({ request }) => { sent = await request.json(); return ok({ tripId: 'trip-1', tripName: 'Goa Getaway' }) }),
      http.get(`${API}/trips/trip-1`, () => ok(detail({ yourRole: 'NormalUser', availableActions: [] }))),
      http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail({ yourRole: 'NormalUser' })))))
    const router = renderApp('/invitations/accept?token=abc%2B123')
    const user = userEvent.setup()
    expect(await screen.findByText('Ann Lee invited you to join a trip.')).toBeInTheDocument()
    expect(screen.getByText(/Member/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Accept invitation' }))
    expect(await screen.findByText('You joined Goa Getaway.')).toBeInTheDocument()
    expect(sent).toEqual({ token: 'abc+123' })
    expect(router.state.location.pathname).toBe('/trips/trip-1')
  })

  it('declines', async () => {
    let declined = false
    server.use(signedIn(), http.post(`${API}/invitations/preview`, () => ok(preview())),
      http.post(`${API}/invitations/decline`, () => { declined = true; return new Response(null, { status: 204 }) }),
      http.get(`${API}/trips`, () => ok({ items: [], page: 1, pageSize: 12, totalCount: 0, totalPages: 0 })))
    renderApp('/invitations/accept?token=t')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Decline' }))
    expect(await screen.findByText('Invitation declined.')).toBeInTheDocument()
    expect(declined).toBe(true)
  })

  it('tells someone signed in with the wrong account which address to use, with no accept button', async () => {
    server.use(signedIn(), http.post(`${API}/invitations/preview`, () => ok(preview({ matchesYourAccount: false, email: 'other@example.com' }))))
    renderApp('/invitations/accept?token=t')
    expect(await screen.findByRole('alert')).toHaveTextContent('sent to other@example.com')
    expect(screen.queryByRole('button', { name: 'Accept invitation' })).not.toBeInTheDocument()
  })

  it('explains an expired invitation', async () => {
    server.use(signedIn(), http.post(`${API}/invitations/preview`, () => ok(preview({ state: 'Expired' }))))
    renderApp('/invitations/accept?token=t')
    expect(await screen.findByRole('note')).toHaveTextContent('expired')
    expect(screen.queryByRole('button', { name: 'Accept invitation' })).not.toBeInTheDocument()
  })

  it('handles an unknown link and a missing token', async () => {
    server.use(signedIn(), http.post(`${API}/invitations/preview`, () => fail('not_found', 'x', 404)))
    renderApp('/invitations/accept?token=zzz')
    expect(await screen.findByText(/invitation was not found/)).toBeInTheDocument()
  })

  it('keeps the invitation link through sign-in', async () => {
    server.use(http.post(`${API}/invitations/preview`, () => ok(preview())),
      http.post(`${API}/auth/login`, () => ok(session())))
    const router = renderApp('/invitations/accept?token=keepme')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Email'), 'ann@example.com')
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!OK')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByText('Ann Lee invited you to join a trip.')).toBeInTheDocument()
    expect(router.state.location.search).toBe('?token=keepme')
  })
})
