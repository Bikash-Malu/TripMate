import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { plannerOptions } from '@/features/planner/fixtures'
import { detail, membersOf, page, summary } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { Favorites } from './types'

const signedIn = () => http.post(`${API}/auth/refresh`, () => ok(session()))
const favs = (over: Partial<Favorites> = {}): Favorites => ({ destinations: [], trips: [], maxFavorites: 100, ...over })
const kyoto = { id: 'f1', name: 'Kyoto, Japan', note: 'Autumn leaves', addedAtUtc: '2099-01-01T00:00:00Z' }
const goa = { id: 'f2', tripId: 'trip-1', name: 'Goa Getaway', destination: 'Goa, India', startDate: '2099-03-10', endDate: '2099-03-14', status: 'Upcoming' as const }

describe('favorites page', () => {
  it('shows saved destinations and starred trips', async () => {
    server.use(signedIn(), http.get(`${API}/favorites`, () => ok(favs({ destinations: [kyoto], trips: [goa] }))))
    renderApp('/favorites')
    const dest = await screen.findByRole('list', { name: 'Saved destinations' })
    expect(within(dest).getByText('Kyoto, Japan')).toBeInTheDocument()
    expect(within(dest).getByText('Autumn leaves')).toBeInTheDocument()
    expect(within(dest).getByRole('link', { name: 'Plan Kyoto, Japan with AI' })).toHaveAttribute('href', '/planner?destination=Kyoto%2C%20Japan')
    const trips = screen.getByRole('list', { name: 'Favorite trips' })
    expect(within(trips).getByRole('link', { name: 'Goa Getaway' })).toHaveAttribute('href', '/trips/trip-1')
  })

  it('invites the first favorite when there are none', async () => {
    server.use(signedIn())
    renderApp('/favorites')
    expect(await screen.findByText('No saved destinations')).toBeInTheDocument()
    expect(screen.getByText(/No favorite trips/)).toBeInTheDocument()
  })

  it('adds a trip chosen from the dropdown, listing only trips that are not favorites yet', async () => {
    let added: string | undefined
    server.use(signedIn(),
      http.get(`${API}/trips`, () => ok(page([summary({ id: 'trip-1', name: 'Goa Getaway' }), summary({ id: 'trip-2', name: 'Kyoto Trip' })]))),
      http.get(`${API}/favorites`, () => ok(favs({ trips: [goa] }))),
      http.post(`${API}/favorites/trips/:id`, ({ params }) => { added = String(params.id); return ok(favs({ trips: [goa] })) }))
    renderApp('/favorites')
    const user = userEvent.setup()
    const select = await screen.findByLabelText('Choose a trip')
    await screen.findByRole('option', { name: /Kyoto Trip/ })
    expect(screen.queryByRole('option', { name: /Goa Getaway/ })).not.toBeInTheDocument()
    await user.selectOptions(select, 'trip-2')
    await user.click(screen.getByRole('button', { name: 'Add' }))
    await screen.findByText('Trip added to favorites.')
    expect(added).toBe('trip-2')
  })

  it('saves a destination', async () => {
    let body: unknown
    server.use(signedIn(), http.post(`${API}/favorites/destinations`, async ({ request }) => { body = await request.json(); return ok(favs({ destinations: [kyoto] })) }))
    renderApp('/favorites')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Destination'), ' Kyoto, Japan ')
    await user.type(screen.getByLabelText('Note (optional)'), 'Autumn leaves')
    await user.click(screen.getByRole('button', { name: 'Save destination' }))
    expect(await screen.findByText('Destination saved.')).toBeInTheDocument()
    expect(body).toEqual({ name: 'Kyoto, Japan', note: 'Autumn leaves' })
    expect(await screen.findByRole('list', { name: 'Saved destinations' })).toBeInTheDocument()
    expect(screen.getByLabelText('Destination')).toHaveValue('')
  })

  it('asks for a destination before sending anything', async () => {
    let calls = 0
    server.use(signedIn(), http.post(`${API}/favorites/destinations`, () => { calls++; return ok(favs()) }))
    renderApp('/favorites')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Save destination' }))
    expect(await screen.findByText('Enter a destination')).toBeInTheDocument()
    expect(calls).toBe(0)
  })

  it('removes a destination and a trip', async () => {
    const removed: string[] = []
    let current = favs({ destinations: [kyoto], trips: [goa] })
    server.use(signedIn(), http.get(`${API}/favorites`, () => ok(current)),
      http.delete(`${API}/favorites/:id`, ({ params }) => {
        removed.push(String(params.id))
        current = favs({ destinations: params.id === 'f1' ? [] : current.destinations, trips: params.id === 'f2' ? [] : current.trips })
        return ok(current)
      }))
    renderApp('/favorites')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Remove Kyoto, Japan' }))
    expect(await screen.findByText('Kyoto, Japan removed from favorites.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Remove Goa Getaway from favorites' }))
    expect(await screen.findByText('Goa Getaway removed from favorites.')).toBeInTheDocument()
    expect(removed).toEqual(['f1', 'f2'])
  })

  it('shows the server’s reason when saving is refused', async () => {
    server.use(signedIn(), http.post(`${API}/favorites/destinations`, () => fail('business_rule_violation', 'You can save at most 100 favorites. Remove one first.', 422)))
    renderApp('/favorites')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Destination'), 'Paris')
    await user.click(screen.getByRole('button', { name: 'Save destination' }))
    expect(await screen.findByText(/at most 100 favorites/)).toBeInTheDocument()
  })
})

describe('starring a trip', () => {
  const trip = () => server.use(signedIn(), http.get(`${API}/trips/trip-1`, () => ok(detail())),
    http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail()))))

  it('stars and unstars from the trip page', async () => {
    let current = favs()
    trip()
    server.use(http.get(`${API}/favorites`, () => ok(current)),
      http.post(`${API}/favorites/trips/trip-1`, () => { current = favs({ trips: [goa] }); return ok(current) }),
      http.delete(`${API}/favorites/f2`, () => { current = favs(); return ok(current) }))
    renderApp('/trips/trip-1')
    const user = userEvent.setup()
    const star = await screen.findByRole('button', { name: 'Add trip to favorites' })
    expect(star).toHaveAttribute('aria-pressed', 'false')
    await user.click(star)
    expect(await screen.findByText('Added to favorites.')).toBeInTheDocument()
    const on = await screen.findByRole('button', { name: 'Remove trip from favorites' })
    expect(on).toHaveAttribute('aria-pressed', 'true')
    await user.click(on)
    expect(await screen.findByText('Removed from favorites.')).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Add trip to favorites' })).toBeInTheDocument()
  })

  it('shows it already starred', async () => {
    trip()
    server.use(http.get(`${API}/favorites`, () => ok(favs({ trips: [goa] }))))
    renderApp('/trips/trip-1')
    expect(await screen.findByRole('button', { name: 'Remove trip from favorites' })).toBeInTheDocument()
  })
})

describe('planner prefill', () => {
  it('starts the planner with the chosen destination', async () => {
    server.use(signedIn(), http.get(`${API}/planner/options`, () => ok(plannerOptions)))
    renderApp('/planner?destination=Kyoto%2C%20Japan')
    expect(await screen.findByLabelText('Destination')).toHaveValue('Kyoto, Japan')
  })
})
