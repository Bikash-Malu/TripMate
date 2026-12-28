import { render, waitFor } from '@testing-library/react'
import { act } from 'react'
import { http } from 'msw'
import { createMemoryRouter, Outlet, RouterProvider } from 'react-router-dom'
import { renderApp } from '@/tests/renderApp'
import { API, ok, server, session } from '@/tests/server'
import { DocumentTitle } from './DocumentTitle'

function Shell() {
  return <><DocumentTitle /><Outlet /></>
}

const tree = [{
  element: <Shell />,
  children: [
    { path: 'plain', element: <p>plain</p> },
    { path: 'area', element: <Outlet />, handle: { title: 'Area' }, children: [
      { path: 'inner', element: <p>inner</p>, handle: { title: 'Inner page' } },
      { path: 'other', element: <p>other</p> },
    ] },
  ],
}]

function open(path: string) {
  const router = createMemoryRouter(tree, { initialEntries: [path] })
  render(<RouterProvider router={router} />)
  return router
}

describe('DocumentTitle', () => {
  it('shows the app name when the page has no title', async () => {
    open('/plain')
    await waitFor(() => expect(document.title).toBe('TripMate AI'))
  })

  it('shows "<page> | TripMate AI" and prefers the deepest page', async () => {
    open('/area/inner')
    await waitFor(() => expect(document.title).toBe('Inner page | TripMate AI'))
  })

  it('falls back to the parent title, and follows navigation', async () => {
    const router = open('/area/other')
    await waitFor(() => expect(document.title).toBe('Area | TripMate AI'))

    await act(async () => { await router.navigate('/area/inner') })
    await waitFor(() => expect(document.title).toBe('Inner page | TripMate AI'))

    await act(async () => { await router.navigate('/plain') })
    await waitFor(() => expect(document.title).toBe('TripMate AI'))
  })
})

describe('page titles in the app', () => {
  it('names the sign-in page', async () => {
    renderApp('/login')
    await waitFor(() => expect(document.title).toBe('Sign in | TripMate AI'))
  })

  it('names a signed-in page, and an unknown address', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())))
    const router = renderApp('/settings')
    await waitFor(() => expect(document.title).toBe('Settings | TripMate AI'))

    await act(async () => { await router.navigate('/no-such-page') })
    await waitFor(() => expect(document.title).toBe('Page not found | TripMate AI'))
  })
})
