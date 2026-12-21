import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { API, ok, server, session } from '@/tests/server'
import { renderApp } from '@/tests/renderApp'

describe('app shell (signed in)', () => {
  beforeEach(() => server.use(http.post(`${API}/auth/refresh`, () => ok(session()))))

  it('redirects / to the dashboard', async () => {
    renderApp('/')
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
  })

  it('renders main navigation links', async () => {
    renderApp('/trips')
    await screen.findByRole('heading', { name: 'My Trips' })
    const nav = screen.getAllByRole('navigation', { name: 'Main' })[0]!
    expect(nav).toHaveTextContent('AI Trip Planner')
    expect(nav).toHaveTextContent('Favorites')
  })

  it('shows a not-found state for unknown routes', async () => {
    renderApp('/nope')
    expect(await screen.findByText('Page not found')).toBeInTheDocument()
  })

  it('toggles the dark theme', async () => {
    renderApp('/dashboard')
    await userEvent.click(await screen.findByRole('button', { name: 'Toggle theme' }))
    expect(document.documentElement).toHaveClass('dark')
  })
})
