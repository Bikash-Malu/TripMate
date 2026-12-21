import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail, membersOf } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'

const setup = () => server.use(
  http.post(`${API}/auth/refresh`, () => ok(session())),
  http.get(`${API}/trips/trip-1`, () => ok(detail())),
  http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail()))),
)

describe('assistant page', () => {
  it('sends a question and shows the answer, remembering the conversation for the next question', async () => {
    const bodies: { message: string; history: { role: string; text: string }[] }[] = []
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, async ({ request }) => {
      const b = (await request.json()) as (typeof bodies)[number]
      bodies.push(b)
      return ok({ reply: `Reply ${bodies.length}` })
    }))
    renderApp('/trips/trip-1/assistant')
    const user = userEvent.setup()
    const box = await screen.findByLabelText('Your question')
    await user.type(box, '  What to pack?  ')
    await user.click(screen.getByRole('button', { name: /Send/ }))
    const log = screen.getByRole('log', { name: 'Conversation' })
    expect(await within(log).findByText('Reply 1')).toBeInTheDocument()
    expect(within(log).getByText('What to pack?')).toBeInTheDocument()
    expect(box).toHaveValue('')

    await user.type(box, 'And the weather?{Enter}')
    expect(await within(log).findByText('Reply 2')).toBeInTheDocument()
    expect(bodies[0]).toEqual({ message: 'What to pack?', history: [] })
    expect(bodies[1]).toEqual({ message: 'And the weather?', history: [{ role: 'user', text: 'What to pack?' }, { role: 'assistant', text: 'Reply 1' }] })
  })

  it('types a long answer out gradually, and Stop shows the rest at once', async () => {
    const long = 'word '.repeat(300).trim()
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, () => ok({ reply: long })))
    renderApp('/trips/trip-1/assistant')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Your question'), 'Hi{Enter}')
    const stop = await screen.findByRole('button', { name: 'Stop typing' })
    const log = screen.getByRole('log', { name: 'Conversation' })
    expect(log).not.toHaveTextContent(long)
    await user.click(stop)
    expect(log).toHaveTextContent(long)
    expect(screen.queryByRole('button', { name: 'Stop typing' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Send' })).toBeInTheDocument()
  })

  it('offers suggestions that ask straight away', async () => {
    let asked = ''
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, async ({ request }) => { asked = ((await request.json()) as { message: string }).message; return ok({ reply: 'Pack light.' }) }))
    renderApp('/trips/trip-1/assistant')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'What should I pack for this trip?' }))
    expect(await screen.findByText('Pack light.')).toBeInTheDocument()
    expect(asked).toBe('What should I pack for this trip?')
  })

  it('shows the reason when the assistant fails and keeps the conversation', async () => {
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, () => fail('external_service_error', 'The AI assistant could not answer. Please try again.', 502)))
    renderApp('/trips/trip-1/assistant')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Your question'), 'Hello{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('could not answer')
    expect(screen.getByText('Hello')).toBeInTheDocument()
  })

  it('explains rate limiting', async () => {
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, () => new Response(null, { status: 429 })))
    renderApp('/trips/trip-1/assistant')
    await userEvent.setup().type(await screen.findByLabelText('Your question'), 'Hello{Enter}')
    expect(await screen.findByRole('alert')).toHaveTextContent('Too many requests')
  })

  it('will not send an empty or over-long message', async () => {
    let calls = 0
    setup()
    server.use(http.post(`${API}/trips/trip-1/assistant`, () => { calls++; return ok({ reply: 'x' }) }))
    renderApp('/trips/trip-1/assistant')
    const user = userEvent.setup()
    const send = await screen.findByRole('button', { name: /Send/ })
    expect(send).toBeDisabled()
    await user.type(screen.getByLabelText('Your question'), '   ')
    expect(send).toBeDisabled()
    fireEvent.change(screen.getByLabelText('Your question'), { target: { value: 'y'.repeat(1001) } })
    expect(await screen.findByText(/1 characters too many/)).toBeInTheDocument()
    expect(send).toBeDisabled()
    await waitFor(() => expect(calls).toBe(0))
  })
})
