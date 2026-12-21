import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { apiClient } from '@/services/apiClient'
import { tokenStore } from '@/services/tokenStore'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session, testUser } from '@/tests/server'

describe('protected routes', () => {
  it('redirects anonymous visitors to login', async () => {
    const router = renderApp('/trips')
    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/login')
  })

  it('restores the session from the refresh cookie', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())))
    renderApp('/trips')
    expect(await screen.findByRole('heading', { name: 'My Trips' })).toBeInTheDocument()
    expect(tokenStore.get()).toBe('access-1')
  })

  it('bounces signed-in users away from the login page', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())))
    const router = renderApp('/login')
    await waitFor(() => expect(router.state.location.pathname).toBe('/dashboard'))
  })
})

describe('login', () => {
  it('signs in and lands on the dashboard', async () => {
    server.use(http.post(`${API}/auth/login`, () => ok(session('tok'))))
    renderApp('/login')
    await userEvent.type(await screen.findByLabelText('Email'), 'ann@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'Passw0rd!OK')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
    expect(tokenStore.get()).toBe('tok')
  })

  it('shows the server message for invalid credentials', async () => {
    server.use(http.post(`${API}/auth/login`, () => fail('unauthorized', 'Invalid email or password.', 401)))
    renderApp('/login')
    await userEvent.type(await screen.findByLabelText('Email'), 'ann@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByText('Invalid email or password.')).toBeInTheDocument()
    expect(tokenStore.get()).toBeNull()
  })

  it('validates required fields before calling the API', async () => {
    renderApp('/login')
    await userEvent.click(await screen.findByRole('button', { name: 'Sign in' }))
    expect(await screen.findByText('Email is required')).toBeInTheDocument()
    expect(screen.getByText('Password is required')).toBeInTheDocument()
  })

  it('signs out and returns to login', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())))
    renderApp('/dashboard')
    await userEvent.click(await screen.findByRole('button', { name: /sign out/i }))
    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
    expect(tokenStore.get()).toBeNull()
  })
})

describe('register', () => {
  const fill = async (over: Partial<Record<string, string>> = {}) => {
    const v = { first: 'Ann', last: 'Lee', email: 'ann@example.com', pw: 'Passw0rd!OK', confirm: 'Passw0rd!OK', ...over }
    await userEvent.type(await screen.findByLabelText('First name'), v.first)
    await userEvent.type(screen.getByLabelText('Last name'), v.last)
    await userEvent.type(screen.getByLabelText('Email'), v.email)
    await userEvent.type(screen.getByLabelText('Password'), v.pw)
    await userEvent.type(screen.getByLabelText('Confirm password'), v.confirm)
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))
  }

  it('rejects weak passwords and mismatches on the client', async () => {
    renderApp('/register')
    await fill({ pw: 'weak', confirm: 'different' })
    expect(await screen.findByText('Password must be at least 8 characters')).toBeInTheDocument()
    expect(screen.getByText('Passwords do not match')).toBeInTheDocument()
  })

  it('creates the account and signs in', async () => {
    let body: unknown
    server.use(http.post(`${API}/auth/register`, async ({ request }) => {
      body = await request.json()
      return ok(session(), 201)
    }))
    renderApp('/register')
    await fill()
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
    expect(body).toEqual({ firstName: 'Ann', lastName: 'Lee', email: 'ann@example.com', password: 'Passw0rd!OK' })
  })

  it('shows a duplicate-email error from the server', async () => {
    server.use(http.post(`${API}/auth/register`, () =>
      fail('business_rule_violation', 'An account with this email already exists.', 422)))
    renderApp('/register')
    await fill()
    expect(await screen.findByText('An account with this email already exists.')).toBeInTheDocument()
  })
})

describe('password reset', () => {
  it('shows the generic confirmation after requesting a link', async () => {
    server.use(http.post(`${API}/auth/forgot-password`, () => ok({ message: 'If that email is registered, a reset link has been sent.' })))
    renderApp('/forgot-password')
    await userEvent.type(await screen.findByLabelText('Email'), 'ann@example.com')
    await userEvent.click(screen.getByRole('button', { name: 'Send reset link' }))
    expect(await screen.findByRole('status')).toHaveTextContent('If that email is registered')
  })

  it('submits the token from the link and confirms', async () => {
    let body: unknown
    server.use(http.post(`${API}/auth/reset-password`, async ({ request }) => {
      body = await request.json()
      return ok({ message: 'done' })
    }))
    renderApp('/reset-password?email=ann%40example.com&token=abc123')
    await userEvent.type(await screen.findByLabelText('New password'), 'BrandNew123!')
    await userEvent.type(screen.getByLabelText('Confirm new password'), 'BrandNew123!')
    await userEvent.click(screen.getByRole('button', { name: 'Reset password' }))
    expect(await screen.findByText('Your password has been reset.')).toBeInTheDocument()
    expect(body).toEqual({ email: 'ann@example.com', token: 'abc123', newPassword: 'BrandNew123!' })
  })

  it('shows the server error for an expired link', async () => {
    server.use(http.post(`${API}/auth/reset-password`, () =>
      fail('business_rule_violation', 'The reset link is invalid or has expired.', 422)))
    renderApp('/reset-password?email=a%40b.com&token=old')
    await userEvent.type(await screen.findByLabelText('New password'), 'BrandNew123!')
    await userEvent.type(screen.getByLabelText('Confirm new password'), 'BrandNew123!')
    await userEvent.click(screen.getByRole('button', { name: 'Reset password' }))
    expect(await screen.findByText('The reset link is invalid or has expired.')).toBeInTheDocument()
  })

  it('handles an incomplete link', async () => {
    renderApp('/reset-password')
    expect(await screen.findByRole('alert')).toHaveTextContent('incomplete')
  })
})

describe('profile', () => {
  it('saves changes through the API', async () => {
    server.use(
      http.post(`${API}/auth/refresh`, () => ok(session())),
      http.put(`${API}/auth/me`, async ({ request }) =>
        ok({ ...testUser, ...(await request.json() as object), firstName: 'Anna' })),
    )
    renderApp('/profile')
    const first = await screen.findByLabelText('First name')
    await userEvent.clear(first)
    await userEvent.type(first, 'Anna')
    await userEvent.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText('Profile saved.')).toBeInTheDocument()
  })

  describe('photo', () => {
    const withPhoto = { ...testUser, photoUpdatedAtUtc: '2099-01-01T00:00:00Z' }
    beforeEach(() => { URL.createObjectURL = vi.fn(() => 'blob:photo') })

    it('uploads a chosen image and shows it', async () => {
      let contentType: string | null = null
      server.use(
        http.post(`${API}/auth/refresh`, () => ok(session())),
        http.put(`${API}/profile/photo`, ({ request }) => { contentType = request.headers.get('content-type'); return ok(withPhoto) }),
        http.get(`${API}/profile/photo`, () => new HttpResponse(new Uint8Array([0x89, 0x50, 0x4e, 0x47]), { headers: { 'Content-Type': 'image/png' } })),
      )
      renderApp('/profile')
      const input = await screen.findByLabelText('Profile photo file')
      await userEvent.upload(input, new File([new Uint8Array([0x89, 0x50])], 'me.png', { type: 'image/png' }))
      expect(await screen.findByText('Profile photo updated.')).toBeInTheDocument()
      expect(contentType).toMatch(/^multipart\/form-data/)
      expect(await screen.findByRole('button', { name: 'Remove' })).toBeInTheDocument()
    })

    it('rejects a file that is not an image, without calling the API', async () => {
      let called = false
      server.use(http.post(`${API}/auth/refresh`, () => ok(session())), http.put(`${API}/profile/photo`, () => { called = true; return ok(withPhoto) }))
      renderApp('/profile')
      const input = await screen.findByLabelText('Profile photo file')
      await userEvent.upload(input, new File(['x'], 'notes.pdf', { type: 'application/pdf' }), { applyAccept: false } as never)
      expect(await screen.findByText('Choose a JPG, PNG or WebP image.')).toBeInTheDocument()
      expect(called).toBe(false)
    })

    it('removes the photo', async () => {
      server.use(
        http.post(`${API}/auth/refresh`, () => ok({ ...session(), user: withPhoto })),
        http.get(`${API}/profile/photo`, () => new HttpResponse(new Uint8Array([1]), { headers: { 'Content-Type': 'image/png' } })),
        http.delete(`${API}/profile/photo`, () => ok(testUser)),
      )
      renderApp('/profile')
      await userEvent.click(await screen.findByRole('button', { name: 'Remove' }))
      expect(await screen.findByText('Profile photo removed.')).toBeInTheDocument()
      expect(await screen.findByRole('button', { name: 'Upload photo' })).toBeInTheDocument()
    })
  })
})

describe('token refresh on 401', () => {
  it('refreshes once and retries the original request', async () => {
    tokenStore.set('expired')
    let refreshCalls = 0
    const seenAuth: (string | null)[] = []
    server.use(
      http.post(`${API}/auth/refresh`, () => { refreshCalls++; return ok(session('fresh')) }),
      http.get(`${API}/things`, ({ request }) => {
        const auth = request.headers.get('authorization')
        seenAuth.push(auth)
        return auth === 'Bearer fresh' ? ok({ n: 1 }) : fail('unauthorized', 'expired', 401)
      }),
    )
    const [a, b] = await Promise.all([apiClient.get('/things'), apiClient.get('/things')])
    expect(a.data.data).toEqual({ n: 1 })
    expect(b.data.data).toEqual({ n: 1 })
    expect(refreshCalls).toBe(1) // single-flight: parallel 401s share one rotation
    expect(seenAuth).toContain('Bearer expired')
  })

  it('signs the user out when refresh fails', async () => {
    server.use(
      http.post(`${API}/auth/refresh`, ({ request }) => {
        void request
        return fail('unauthorized', 'x', 401)
      }),
      http.get(`${API}/things`, () => fail('unauthorized', 'expired', 401)),
    )
    tokenStore.set('expired')
    await expect(apiClient.get('/things')).rejects.toBeTruthy()
    expect(tokenStore.get()).toBeNull()
  })
})
