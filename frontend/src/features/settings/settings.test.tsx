import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { renderApp } from '@/tests/renderApp'
import { API, ok, server, session } from '@/tests/server'

describe('settings', () => {
  it('switches theme and remembers it', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())))
    renderApp('/settings')
    await userEvent.click(await screen.findByRole('button', { name: /switch to dark/i }))
    expect(document.documentElement).toHaveClass('dark')
    expect(localStorage.getItem('tripmate.theme')).toBe('dark')
    expect(screen.getByRole('button', { name: /switch to light/i })).toBeInTheDocument()
  })
})
