import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { useState } from 'react'
import { API, ok, server } from '@/tests/server'
import { DestinationField } from './DestinationField'
import { googleMapsUrl } from './mapsUrl'
import { PlaceImage } from './PlaceImage'

const wrap = (ui: React.ReactNode) => {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={qc}>{ui}</QueryClientProvider>)
}

function Harness({ onValue }: { onValue?: (v: string) => void }) {
  const [value, setValue] = useState('')
  return <DestinationField label="Destination" value={value} onChange={(v) => { setValue(v); onValue?.(v) }} />
}

const places = [
  { name: 'Jaipur', label: 'Jaipur, Rajasthan, India', country: 'India', latitude: 26.9, longitude: 75.8 },
  { name: 'Jaipur', label: 'Jaipur, Odisha, India', country: 'India', latitude: 19.0, longitude: 82.0 },
]

describe('googleMapsUrl', () => {
  it('builds an encoded search link with no API key', () => {
    const url = googleMapsUrl('Hawa Mahal', 'Jaipur & more')
    expect(url).toBe('https://www.google.com/maps/search/?api=1&query=Hawa%20Mahal%20Jaipur%20%26%20more')
    expect(url).not.toMatch(/key=/)
  })

  it('skips empty parts', () => {
    expect(googleMapsUrl('  Goa ', null, '')).toBe('https://www.google.com/maps/search/?api=1&query=Goa')
  })
})

describe('DestinationField', () => {
  it('suggests places while typing and fills in the chosen one', async () => {
    let asked = ''
    server.use(http.get(`${API}/places/search`, ({ request }) => { asked = new URL(request.url).searchParams.get('q') ?? ''; return ok(places) }))
    const user = userEvent.setup()
    wrap(<Harness />)

    await user.type(screen.getByRole('combobox', { name: 'Destination' }), 'Jaip')
    const option = await screen.findByRole('option', { name: 'Jaipur, Rajasthan, India' })
    expect(asked).toBe('Jaip')
    await user.click(option)

    expect(screen.getByRole('combobox', { name: 'Destination' })).toHaveValue('Jaipur, Rajasthan, India')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it('works with the keyboard', async () => {
    server.use(http.get(`${API}/places/search`, () => ok(places)))
    const user = userEvent.setup()
    wrap(<Harness />)

    await user.type(screen.getByRole('combobox'), 'Jaip')
    await screen.findByRole('listbox')
    await user.keyboard('{ArrowDown}{ArrowDown}{Enter}')
    expect(screen.getByRole('combobox')).toHaveValue('Jaipur, Odisha, India')
  })

  it('does not search for a single character, and typing freely still works', async () => {
    let calls = 0
    server.use(http.get(`${API}/places/search`, () => { calls++; return ok(places) }))
    const user = userEvent.setup()
    let last = ''
    wrap(<Harness onValue={(v) => { last = v }} />)

    await user.type(screen.getByRole('combobox'), 'J')
    await new Promise((r) => setTimeout(r, 450))
    expect(calls).toBe(0)
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()

    await user.type(screen.getByRole('combobox'), 'ust a village')
    expect(last).toBe('Just a village')
  })

  it('closes the list on Escape', async () => {
    server.use(http.get(`${API}/places/search`, () => ok(places)))
    const user = userEvent.setup()
    wrap(<Harness />)
    await user.type(screen.getByRole('combobox'), 'Jaip')
    await screen.findByRole('listbox')
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it('shows no list and no error when the lookup fails', async () => {
    server.use(http.get(`${API}/places/search`, () => new Response(null, { status: 500 })))
    const user = userEvent.setup()
    wrap(<Harness />)
    await user.type(screen.getByRole('combobox'), 'Jaip')
    await waitFor(() => expect(screen.queryByRole('listbox')).not.toBeInTheDocument())
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})

describe('PlaceImage', () => {
  it('shows the picture with a credit link', async () => {
    server.use(http.get(`${API}/places/image`, () => ok({ url: 'https://upload.wikimedia.org/h.jpg', title: 'Hawa Mahal', pageUrl: 'https://en.wikipedia.org/wiki/Hawa_Mahal' })))
    wrap(<PlaceImage query="Hawa Mahal Jaipur" />)

    const img = await screen.findByRole('img', { name: 'Hawa Mahal' })
    expect(img).toHaveAttribute('src', 'https://upload.wikimedia.org/h.jpg')
    expect(img.closest('a')).toHaveAttribute('href', 'https://en.wikipedia.org/wiki/Hawa_Mahal')
    expect(img.closest('a')).toHaveAttribute('rel', 'noopener noreferrer')
  })

  it('renders nothing when there is no picture', async () => {
    let asked = false
    server.use(http.get(`${API}/places/image`, () => { asked = true; return ok(null) }))
    const { container } = wrap(<PlaceImage query="Some Cafe" />)
    await waitFor(() => expect(asked).toBe(true))
    expect(container).toBeEmptyDOMElement()
  })
})
