import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import { itinerary, plannerOptions } from './fixtures'
import type { Itinerary } from './types'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const options = () => http.get(`${API}/planner/options`, () => ok(plannerOptions))
const dashboardEmpty = () => [
  http.get(`${API}/dashboard/summary`, () => ok({ totalTrips: 1, upcomingTrips: 0, completedTrips: 0, totalTravelers: 1, totalPlannedBudget: [], totalActualExpenses: [], pendingContributions: [], upcomingTravelDates: [], favoriteDestinations: [] })),
  http.get(`${API}/dashboard/statistics`, () => ok({ monthlyTravel: [], budgetDistribution: [], expenseCategories: [], paymentStatus: [] })),
  http.get(`${API}/dashboard/recent-activity`, () => ok([])),
]

describe('planner form', () => {
  it('shows validation errors and sends nothing when submitted empty', async () => {
    let calls = 0
    server.use(signedIn(), options(), http.post(`${API}/planner/generate`, () => { calls++; return ok(itinerary(), 201) }))
    renderApp('/planner')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Generate itinerary' }))

    expect(await screen.findByText('Where do you want to go?')).toBeInTheDocument()
    expect(screen.getByText('Choose a start date')).toBeInTheDocument()
    expect(screen.getByText('Enter your total budget')).toBeInTheDocument()
    expect(screen.getByText('Choose at least one interest')).toBeInTheDocument()
    expect(calls).toBe(0)
  })

  it('offers interests from the server and the user’s preferred currency', async () => {
    server.use(signedIn(), options())
    renderApp('/planner')
    expect(await screen.findByRole('checkbox', { name: 'Culture' })).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Nature' })).toBeInTheDocument()
    expect(screen.getByLabelText('Currency')).toHaveValue('INR')
  })

  async function fillValid(user: ReturnType<typeof userEvent.setup>) {
    await user.type(await screen.findByLabelText('Destination'), 'Jaipur, India')
    await user.type(screen.getByLabelText('Start date'), '2099-03-10')
    await user.type(screen.getByLabelText('End date'), '2099-03-11')
    await user.type(screen.getByLabelText('Total budget'), '50000')
    await user.click(screen.getByRole('checkbox', { name: 'Culture' }))
    await user.click(screen.getByRole('checkbox', { name: 'Food' }))
    await user.type(screen.getByLabelText(/Anything else/), 'Vegetarian')
  }

  it('sends the cleaned request, then opens the generated itinerary', async () => {
    let body: unknown
    server.use(signedIn(), options(), ...dashboardEmpty(),
      http.post(`${API}/planner/generate`, async ({ request }) => { body = await request.json(); return ok(itinerary(), 201) }))
    renderApp('/planner')
    const user = userEvent.setup()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Generate itinerary' }))

    expect(await screen.findByRole('heading', { name: 'Pink City Escape' })).toBeInTheDocument()
    expect(body).toEqual({
      destination: 'Jaipur, India', startDate: '2099-03-10', endDate: '2099-03-11', budget: 50000, currency: 'INR',
      groupType: 'Friends', travelers: 2, interests: ['Culture', 'Food'], pace: 'Moderate', accommodation: 'MidRange', notes: 'Vegetarian',
    })
  })

  it('shows progress while the AI works and blocks double submits', async () => {
    let release!: () => void
    const gate = new Promise<void>((r) => { release = r })
    let calls = 0
    server.use(signedIn(), options(), ...dashboardEmpty(),
      http.post(`${API}/planner/generate`, async () => { calls++; await gate; return ok(itinerary(), 201) }))
    renderApp('/planner')
    const user = userEvent.setup()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Generate itinerary' }))

    expect(await screen.findByRole('status')).toHaveTextContent(/Planning your trip/)
    expect(screen.getByRole('button', { name: /Planning/ })).toBeDisabled()
    expect(screen.getByLabelText('Destination')).toBeDisabled()
    expect(calls).toBe(1)
    release()
    await screen.findByRole('heading', { name: 'Pink City Escape' })
  })

  it('keeps the form and explains when AI is not configured', async () => {
    server.use(signedIn(), options(),
      http.post(`${API}/planner/generate`, () => fail('not_configured', 'AI itinerary generation is not configured on this server.', 503)))
    renderApp('/planner')
    const user = userEvent.setup()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Generate itinerary' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('AI itinerary generation is not configured on this server.')
    expect(screen.getByLabelText('Destination')).toHaveValue('Jaipur, India')
    expect(screen.getByRole('button', { name: 'Generate itinerary' })).toBeEnabled()
  })

  it('maps server-side field errors onto the fields', async () => {
    server.use(signedIn(), options(),
      http.post(`${API}/planner/generate`, () => fail('validation_error', 'One or more validation errors occurred.', 400, { Destination: ['Destination is not supported.'] })))
    renderApp('/planner')
    const user = userEvent.setup()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Generate itinerary' }))
    expect(await screen.findByText('Destination is not supported.')).toBeInTheDocument()
  })
})

describe('itinerary page', () => {
  const load = (data: Itinerary = itinerary()) => server.use(signedIn(), http.get(`${API}/trips/trip-1/itinerary`, () => ok(data)))

  it('shows the days and the cost of each stop', async () => {
    load()
    renderApp('/trips/trip-1/itinerary')

    expect(await screen.findByRole('heading', { name: 'Pink City Escape' })).toBeInTheDocument()
    expect(screen.getByText(/Day 1 · Old city/)).toBeInTheDocument()
    expect(screen.getByText(/Day 2 · Forts/)).toBeInTheDocument()
    expect(screen.getByText('Mystery Cafe')).toBeInTheDocument()
    // places are not looked up any more, so nothing is marked verified or unverified
    expect(screen.queryByText(/Unverified|Verified|could not be confirmed/)).not.toBeInTheDocument()
    expect(screen.queryByRole('note')).not.toBeInTheDocument()
  })

  it('warns when the plan is over budget', async () => {
    load(itinerary({ overBudget: true, estimatedTotal: 60000, budget: 50000 }))
    renderApp('/trips/trip-1/itinerary')
    expect(await screen.findByText(/Over budget by/)).toBeInTheDocument()
    expect(screen.queryByRole('note')).not.toBeInTheDocument()
  })

  it('shows a friendly message when the trip is missing or not yours', async () => {
    server.use(signedIn(), http.get(`${API}/trips/trip-1/itinerary`, () => fail('not_found', 'Trip not found', 404)))
    renderApp('/trips/trip-1/itinerary')
    expect(await screen.findByText(/couldn't find this itinerary/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
  })

  it('is read-only for people who are not trip managers', async () => {
    load(itinerary({ yourRole: 'NormalUser' }))
    renderApp('/trips/trip-1/itinerary')
    await screen.findByText('Hawa Mahal')
    expect(screen.getByText(/Only a trip manager can change/)).toBeInTheDocument()
    for (const name of [/Move .* up/, /Edit /, /Delete /, /Add stop/, /Regenerate/]) expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
  })

  it('moves an item down and updates the page from the server’s answer', async () => {
    let body: unknown
    load()
    server.use(http.put(`${API}/trips/trip-1/itinerary/order`, async ({ request }) => {
      body = await request.json()
      const d = itinerary()
      d.days[0]!.items.reverse()
      return ok(d)
    }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Move Hawa Mahal down' }))

    await waitFor(() => expect(body).toEqual({ days: [{ dayId: 'day-1', itemIds: ['b', 'a'] }, { dayId: 'day-2', itemIds: ['c', 'd'] }] }))
    await waitFor(() => {
      const names = screen.getAllByRole('listitem').map((li) => li.textContent ?? '')
      expect(names.findIndex((t) => t.includes('Mystery Cafe'))).toBeLessThan(names.findIndex((t) => t.includes('Hawa Mahal')))
    })
  })

  it('cannot move the first item up or the last item down', async () => {
    load()
    renderApp('/trips/trip-1/itinerary')
    expect(await screen.findByRole('button', { name: 'Move Hawa Mahal up' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Move Taxi down' })).toBeDisabled()
  })

  it('moves an item to another day', async () => {
    let body: unknown
    load()
    server.use(http.put(`${API}/trips/trip-1/itinerary/order`, async ({ request }) => { body = await request.json(); return ok(itinerary()) }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.selectOptions(await screen.findByLabelText('Move Hawa Mahal to another day'), 'day-2')
    await waitFor(() => expect(body).toEqual({ days: [{ dayId: 'day-1', itemIds: ['b'] }, { dayId: 'day-2', itemIds: ['c', 'd', 'a'] }] }))
  })

  it('asks for confirmation before deleting', async () => {
    let deleted = ''
    load()
    server.use(http.delete(`${API}/trips/trip-1/itinerary/items/:id`, ({ params }) => {
      deleted = String(params.id)
      const d = itinerary(); d.days[0]!.items = d.days[0]!.items.filter((i) => i.id !== params.id)
      return ok(d)
    }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Delete Mystery Cafe' }))
    expect(deleted).toBe('')
    await user.click(screen.getByRole('button', { name: 'Keep' }))
    expect(screen.getByText('Mystery Cafe')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Delete Mystery Cafe' }))
    await user.click(screen.getByRole('button', { name: /Yes, delete Mystery Cafe/ }))
    await waitFor(() => expect(screen.queryByText('Mystery Cafe')).not.toBeInTheDocument())
    expect(deleted).toBe('b')
  })

  it('edits an item, validating before it calls the API', async () => {
    let body: Record<string, unknown> | undefined
    load()
    server.use(http.put(`${API}/trips/trip-1/itinerary/items/a`, async ({ request }) => {
      body = (await request.json()) as Record<string, unknown>
      const d = itinerary(); d.days[0]!.items[0] = { ...d.days[0]!.items[0]!, name: String(body.name), estimatedCost: Number(body.estimatedCost) }
      return ok(d)
    }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Edit Hawa Mahal' }))

    const form = screen.getByRole('form', { name: 'Edit Hawa Mahal' })
    const name = within(form).getByLabelText('Name')
    await user.clear(name)
    await user.click(within(form).getByRole('button', { name: 'Save changes' }))
    expect(await within(form).findByText('Name is required')).toBeInTheDocument()
    expect(body).toBeUndefined()

    await user.type(name, 'Jal Mahal')
    const cost = within(form).getByLabelText('Estimated cost')
    await user.clear(cost); await user.type(cost, '350.5')
    await user.click(within(form).getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit Hawa Mahal' })).not.toBeInTheDocument())
    expect(body).toMatchObject({ type: 'Attraction', name: 'Jal Mahal', estimatedCost: 350.5, startTime: '09:00', durationMinutes: 60 })
    expect(screen.getByText('Jal Mahal')).toBeInTheDocument()
  })

  it('keeps the edit form open and shows the server’s message if saving fails', async () => {
    load()
    server.use(http.put(`${API}/trips/trip-1/itinerary/items/a`, () => fail('forbidden', 'Only a trip manager can change the itinerary.', 403)))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Edit Hawa Mahal' }))
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText('Only a trip manager can change the itinerary.')).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Edit Hawa Mahal' })).toBeInTheDocument()
  })

  it('adds a stop to a day', async () => {
    let received: { path: string; body: Record<string, unknown> } | undefined
    load()
    server.use(http.post(`${API}/trips/trip-1/itinerary/days/:dayId/items`, async ({ request, params }) => {
      received = { path: String(params.dayId), body: (await request.json()) as Record<string, unknown> }
      const d = itinerary()
      d.days[1]!.items.push({ ...d.days[0]!.items[0]!, id: 'new', name: String(received.body.name) })
      return ok(d)
    }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Add stop to day 2' }))
    const form = screen.getByRole('form', { name: 'Add a stop' })
    await user.type(within(form).getByLabelText('Name'), 'Jantar Mantar')
    await user.click(within(form).getByRole('button', { name: 'Add stop' }))

    expect(await screen.findByText('Jantar Mantar')).toBeInTheDocument()
    expect(received?.path).toBe('day-2')
    expect(received?.body).toMatchObject({ name: 'Jantar Mantar', type: 'Attraction', description: null, address: null })
  })

  it('only regenerates after the user confirms they will lose their edits', async () => {
    let calls = 0
    load()
    server.use(http.post(`${API}/trips/trip-1/itinerary/regenerate`, () => { calls++; return ok(itinerary({ version: 2 })) }))
    renderApp('/trips/trip-1/itinerary')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: /Regenerate/ }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent(/edits you made will be lost/)
    expect(calls).toBe(0)

    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(calls).toBe(0)

    await user.click(screen.getByRole('button', { name: /Regenerate/ }))
    await user.click(screen.getByRole('button', { name: 'Replace itinerary' }))
    await waitFor(() => expect(calls).toBe(1))
    expect(await screen.findByText('Itinerary regenerated.')).toBeInTheDocument()
  })
})

