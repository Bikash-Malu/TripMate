import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import { itinerary } from '@/features/planner/fixtures'
import { detail, membersOf, page, summary } from './fixtures'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const dashboard = () => [
  http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 0, upcomingTrips: 0, completedTrips: 0, totalTravelers: 0, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
  http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
  http.get(`${API}/dashboard/recent-activity`, () => ok([])),
]

describe('my trips list', () => {
  it('shows trips with status, dates, members and budget, linking to the trip', async () => {
    server.use(signedIn(), http.get(`${API}/trips`, () => ok(page([
      summary({ id: 'a', name: 'Goa Getaway', memberCount: 3 }),
      summary({ id: 'b', name: 'Work offsite', destination: 'Berlin', status: 'Cancelled', yourRole: 'NormalUser', totalBudget: 900, currency: 'EUR' }),
    ]))))
    renderApp('/trips')

    const link = await screen.findByRole('link', { name: 'Goa Getaway' })
    expect(link).toHaveAttribute('href', '/trips/a')
    const goa = link.closest('li')!
    expect(within(goa).getByText('Upcoming')).toBeInTheDocument()
    expect(within(goa).getByText('3 members')).toBeInTheDocument()
    expect(within(goa).getByText(/₹40,000/)).toBeInTheDocument()
    const work = screen.getByRole('link', { name: 'Work offsite' }).closest('li')!
    expect(within(work).getByText('Cancelled')).toBeInTheDocument()
    expect(within(work).getByText(/You’re a member/)).toBeInTheDocument()
    expect(within(work).getByText(/€900/)).toBeInTheDocument()
    expect(screen.getByText('2 trips found')).toBeInTheDocument()
  })

  it('offers a way to start when there are no trips', async () => {
    server.use(signedIn(), http.get(`${API}/trips`, () => ok(page([]))))
    renderApp('/trips')
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'Plan with AI' })).toHaveLength(2) // header and empty state
    expect(screen.getByRole('link', { name: 'New trip' })).toHaveAttribute('href', '/trips/new')
  })

  it('sends filters to the server and keeps them in the URL', async () => {
    const seen: URLSearchParams[] = []
    server.use(signedIn(), http.get(`${API}/trips`, ({ request }) => { seen.push(new URL(request.url).searchParams); return ok(page([summary({ id: 'a', name: 'Goa Getaway' })])) }))
    const router = renderApp('/trips')
    const user = userEvent.setup()
    await screen.findByText('Goa Getaway')
    expect(seen[0]!.get('search')).toBeNull()
    expect(seen[0]!.get('pageSize')).toBe('12')

    await user.selectOptions(screen.getByLabelText('Status'), 'Completed')
    await waitFor(() => expect(seen.at(-1)!.get('status')).toBe('Completed'))
    await user.selectOptions(screen.getByLabelText('Sort by'), 'name_asc')
    await waitFor(() => expect(seen.at(-1)!.get('sort')).toBe('name_asc'))
    expect(seen.at(-1)!.get('status')).toBe('Completed') // earlier filter kept
    expect(router.state.location.search).toContain('status=Completed')
    expect(router.state.location.search).toContain('sort=name_asc')
  })

  it('searches after the user pauses typing, not on every keystroke', async () => {
    const searches: (string | null)[] = []
    server.use(signedIn(), http.get(`${API}/trips`, ({ request }) => { searches.push(new URL(request.url).searchParams.get('search')); return ok(page([])) }))
    renderApp('/trips')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Search'), 'lisbon')
    await waitFor(() => expect(searches.at(-1)).toBe('lisbon'))
    expect(searches.filter((s) => s !== null && s !== 'lisbon')).toEqual([]) // no partial "l", "li"...
  })

  it('shows a filtered-empty state with a way to clear', async () => {
    server.use(signedIn(), http.get(`${API}/trips`, () => ok(page([]))))
    renderApp('/trips?status=Archived')
    expect(await screen.findByText('No trips match')).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Clear filters' }))
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
  })

  it('pages through results', async () => {
    const pages: string[] = []
    server.use(signedIn(), http.get(`${API}/trips`, ({ request }) => {
      const p = Number(new URL(request.url).searchParams.get('page') ?? 1)
      pages.push(String(p))
      return ok(page([summary({ id: `t${p}`, name: `Trip on page ${p}` })], { page: p, totalCount: 24, totalPages: 2 }))
    }))
    renderApp('/trips')
    const user = userEvent.setup()
    await screen.findByText('Trip on page 1')
    expect(screen.getByText('Page 1 of 2')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Previous/ })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: /Next/ }))
    expect(await screen.findByText('Trip on page 2')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Next/ })).toBeDisabled()
    expect(pages).toContain('2')
  })

  it('offers a retry when loading fails', async () => {
    let fails = true
    server.use(signedIn(), http.get(`${API}/trips`, () => (fails ? fail('server_error', 'x', 500) : ok(page([summary({ id: 'a', name: 'Back again' })])))))
    renderApp('/trips')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Try again' }, { timeout: 8000 }))
    fails = false
    expect(await screen.findByText('Back again', undefined, { timeout: 8000 })).toBeInTheDocument()
  }, 20000)
})

describe('trip form', () => {
  async function fill(user: ReturnType<typeof userEvent.setup>) {
    await user.type(await screen.findByLabelText('Trip name'), 'Lisbon long weekend')
    await user.type(screen.getByLabelText('Destination'), 'Lisbon, Portugal')
    await user.type(screen.getByLabelText('Start date'), '2099-05-01')
    await user.type(screen.getByLabelText('End date'), '2099-05-04')
    await user.type(screen.getByLabelText('Total budget'), '1200')
  }

  it('validates before sending anything', async () => {
    let calls = 0
    server.use(signedIn(), http.post(`${API}/trips`, () => { calls++; return ok(detail(), 201) }))
    renderApp('/trips/new')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Create trip' }))
    expect(await screen.findByText('Give your trip a name')).toBeInTheDocument()
    expect(screen.getByText('Where are you going?')).toBeInTheDocument()
    expect(screen.getByText('Choose a start date')).toBeInTheDocument()
    expect(screen.getByText('Enter a budget (0 if unknown)')).toBeInTheDocument()
    expect(calls).toBe(0)
  })

  it('rejects an end date before the start date', async () => {
    server.use(signedIn())
    renderApp('/trips/new')
    const user = userEvent.setup()
    await fill(user)
    const end = screen.getByLabelText('End date')
    await user.clear(end); await user.type(end, '2099-04-01')
    await user.click(screen.getByRole('button', { name: 'Create trip' }))
    expect(await screen.findByText('End date cannot be before the start date')).toBeInTheDocument()
  })

  it('creates the trip, then opens it', async () => {
    let body: unknown
    server.use(signedIn(), ...dashboard(),
      http.post(`${API}/trips`, async ({ request }) => { body = await request.json(); return ok(detail({ id: 'new-1', name: 'Lisbon long weekend' }), 201) }),
      http.get(`${API}/trips/new-1`, () => ok(detail({ id: 'new-1', name: 'Lisbon long weekend' }))))
    renderApp('/trips/new')
    const user = userEvent.setup()
    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Create trip' }))

    expect(await screen.findByRole('heading', { name: 'Lisbon long weekend' })).toBeInTheDocument()
    expect(body).toEqual({ name: 'Lisbon long weekend', destination: 'Lisbon, Portugal', startDate: '2099-05-01', endDate: '2099-05-04',
      groupType: 'Friends', budget: 1200, currency: 'INR', description: null })
    expect(await screen.findByText('Trip created.')).toBeInTheDocument()
  })

  it('places server validation errors on their fields', async () => {
    server.use(signedIn(), http.post(`${API}/trips`, () => fail('validation_error', 'Invalid', 400, { Destination: ['Destination is not allowed.'] })))
    renderApp('/trips/new')
    const user = userEvent.setup()
    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Create trip' }))
    expect(await screen.findByText('Destination is not allowed.')).toBeInTheDocument()
    expect(screen.getByLabelText('Destination')).toHaveValue('Lisbon, Portugal')
  })

  it('shows a business-rule error and keeps what was typed', async () => {
    server.use(signedIn(), http.post(`${API}/trips`, () => fail('business_rule_violation', 'Something about the trip is not allowed.', 422)))
    renderApp('/trips/new')
    const user = userEvent.setup()
    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Create trip' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Something about the trip is not allowed.')
    expect(screen.getByLabelText('Trip name')).toHaveValue('Lisbon long weekend')
  })

  it('edits an existing trip with its values filled in', async () => {
    let body: Record<string, unknown> | undefined
    server.use(signedIn(), ...dashboard(),
      http.get(`${API}/trips/trip-1`, () => ok(detail())),
      http.put(`${API}/trips/trip-1`, async ({ request }) => { body = (await request.json()) as Record<string, unknown>; return ok(detail({ name: String(body.name) })) }))
    renderApp('/trips/trip-1/edit')
    const user = userEvent.setup()
    const name = await screen.findByLabelText('Trip name')
    expect(name).toHaveValue('Goa Getaway')
    expect(screen.getByLabelText('Start date')).toHaveValue('2099-03-10')
    expect(screen.getByLabelText('Total budget')).toHaveValue(40000)
    await user.clear(name); await user.type(name, 'Goa Reloaded')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))

    expect(await screen.findByText('Trip updated.')).toBeInTheDocument()
    expect(body).toMatchObject({ name: 'Goa Reloaded', budget: 40000, currency: 'INR', description: 'Beach time' })
  })

  it('does not let a non-manager or a cancelled trip be edited', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => ok(detail({ yourRole: 'NormalUser', availableActions: [] }))))
    renderApp('/trips/trip-1/edit')
    expect(await screen.findByText('Only a trip manager can edit this trip.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Trip name')).not.toBeInTheDocument()
  })
})

describe('trip details', () => {
  const load = (over = {}) => server.use(signedIn(),
    http.get(`${API}/trips/trip-1`, () => ok(detail(over))),
    http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail(over)))))

  it('shows the overview, members and activity', async () => {
    load({ yourRole: 'NormalUser', availableActions: [] })
    renderApp('/trips/trip-1')
    expect(await screen.findByRole('heading', { name: 'Goa Getaway' })).toBeInTheDocument()
    expect(screen.getByText('Starts in 30 days')).toBeInTheDocument()
    expect(screen.getByText('5 days')).toBeInTheDocument()
    expect(screen.getByText('Beach time')).toBeInTheDocument()
    const members = screen.getByRole('heading', { name: 'Members (2)' }).closest('div')!.parentElement!
    expect(within(members).getByText(/Ann Lee/)).toBeInTheDocument()
    expect(within(members).getByText('(you)')).toBeInTheDocument()
    expect(within(members).getByText('Manager')).toBeInTheDocument()
    expect(within(members).getByText('Member')).toBeInTheDocument()
    expect(screen.getByText(/was created/)).toBeInTheDocument()
  })

  it('shows only the actions the server says are available', async () => {
    load({ availableActions: ['edit', 'complete', 'cancel', 'delete'] })
    renderApp('/trips/trip-1')
    await screen.findByRole('heading', { name: 'Goa Getaway' })
    for (const n of [/Edit/, /Mark completed/, /Cancel trip/, /Delete/]) expect(screen.getByText(n)).toBeInTheDocument()
    for (const n of [/Restore/, /Archive/]) expect(screen.queryByRole('button', { name: n })).not.toBeInTheDocument()
  })

  it('shows no actions to a regular member', async () => {
    load({ yourRole: 'NormalUser', availableActions: [] })
    renderApp('/trips/trip-1')
    await screen.findByRole('heading', { name: 'Goa Getaway' })
    expect(screen.queryByRole('group', { name: 'Trip actions' })).not.toBeInTheDocument()
  })

  it('asks before cancelling, then updates the status', async () => {
    let calls = 0
    load()
    server.use(http.post(`${API}/trips/trip-1/cancel`, () => { calls++; return ok(detail({ status: 'Cancelled', daysUntilStart: null, availableActions: ['archive', 'restore', 'delete'] })) }), ...dashboard())
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Cancel trip/ }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent(/restore it later/)
    expect(calls).toBe(0)

    await user.click(screen.getByRole('button', { name: 'Keep trip' }))
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(calls).toBe(0)

    await user.click(screen.getByRole('button', { name: /Cancel trip/ }))
    await user.click(screen.getByRole('button', { name: 'Yes, cancel trip' }))
    expect(await screen.findByText('Trip cancelled.')).toBeInTheDocument()
    expect(calls).toBe(1)
    expect(screen.getByText('Cancelled')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Restore/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Cancel trip/ })).not.toBeInTheDocument()
  })

  it('restores without a confirmation step', async () => {
    load({ status: 'Cancelled', availableActions: ['archive', 'restore', 'delete'] })
    server.use(http.post(`${API}/trips/trip-1/restore`, () => ok(detail())), ...dashboard())
    renderApp('/trips/trip-1')
    await userEvent.setup().click(await screen.findByRole('button', { name: /Restore/ }))
    expect(await screen.findByText('Trip restored.')).toBeInTheDocument()
  })

  it('shows the server’s reason if a status change is refused', async () => {
    load()
    server.use(http.post(`${API}/trips/trip-1/cancel`, () => fail('business_rule_violation', 'Only an upcoming or ongoing trip can be cancelled.', 422)))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Cancel trip/ }))
    await user.click(screen.getByRole('button', { name: 'Yes, cancel trip' }))
    expect(await screen.findByText('Only an upcoming or ongoing trip can be cancelled.')).toBeInTheDocument()
  })

  it('deletes only after confirmation and returns to the list', async () => {
    let deleted = false
    load()
    server.use(http.delete(`${API}/trips/trip-1`, () => { deleted = true; return new Response(null, { status: 204 }) }),
      http.get(`${API}/trips`, () => ok(page([]))), ...dashboard())
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Delete/ }))
    expect(deleted).toBe(false)
    expect(screen.getByRole('alertdialog')).toHaveTextContent(/for everyone/)
    await user.click(screen.getByRole('button', { name: 'Yes, delete trip' }))
    expect(await screen.findByText('No trips yet')).toBeInTheDocument()
    expect(deleted).toBe(true)
    expect(screen.getByText('Trip deleted.')).toBeInTheDocument()
  })

  it('links to the itinerary and flags one that no longer fits the trip', async () => {
    load({ itinerary: { version: 2, dayCount: 3, estimatedTotal: 12000, outOfSync: true } })
    renderApp('/trips/trip-1')
    expect(await screen.findByRole('link', { name: 'View itinerary' })).toHaveAttribute('href', '/trips/trip-1/itinerary')
    expect(screen.getByRole('note')).toHaveTextContent('The trip is now 5 days long but the itinerary covers 3')
  })

  it('points to the planner when there is no itinerary', async () => {
    load()
    renderApp('/trips/trip-1')
    expect(await screen.findByText(/no itinerary yet/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open the AI planner' })).toHaveAttribute('href', '/planner')
  })

  it('shows a friendly message for a trip that is missing or not yours', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => fail('not_found', 'Trip not found', 404)))
    renderApp('/trips/trip-1')
    expect(await screen.findByText(/couldn't find this trip/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
  })
})

describe('itinerary page and trips', () => {
  it('warns when the itinerary no longer matches the trip length and links back to the trip', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1/itinerary`, () => ok(itinerary({ outOfSync: true, endDate: '2099-03-15' }))))
    renderApp('/trips/trip-1/itinerary')
    expect(await screen.findByRole('link', { name: '← Back to trip' })).toHaveAttribute('href', '/trips/trip-1')
    expect(screen.getAllByRole('note')[0]).toHaveTextContent('This trip is now 6 days long but the itinerary covers 2. Regenerate it to fit the new dates.')
  })
})
