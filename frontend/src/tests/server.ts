import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import type { AuthResponse, User } from '@/features/auth/types'

export const API = 'http://localhost:5087/api'

export const ok = <T,>(data: T, status = 200) => HttpResponse.json({ success: true, data, error: null }, { status })
export const fail = (code: string, message: string, status: number, details?: Record<string, string[]>) =>
  HttpResponse.json({ success: false, data: null, error: { code, message, details } }, { status })

export const testUser: User = {
  id: '11111111-1111-1111-1111-111111111111', email: 'ann@example.com', firstName: 'Ann', lastName: 'Lee',
  phoneNumber: null, bio: null, homeCity: null, preferredCurrency: 'INR', photoUpdatedAtUtc: null,
}
export const session = (accessToken = 'access-1'): AuthResponse =>
  ({ accessToken, expiresAtUtc: '2099-01-01T00:00:00Z', user: testUser })

/** Default: anonymous visitor (no refresh cookie). Tests override with server.use(...). */
export const server = setupServer(
  http.post(`${API}/auth/refresh`, () => fail('unauthorized', 'Authentication is required.', 401)),
  http.post(`${API}/auth/logout`, () => new HttpResponse(null, { status: 204 })),
  // The app shell polls these on every page, so tests get empty answers unless they say otherwise.
  http.get(`${API}/notifications/unread-count`, () => ok({ count: 0 })),
  http.get(`${API}/trips`, () => ok({ items: [], page: 1, pageSize: 50, totalCount: 0, totalPages: 0 })),
  // Place search and pictures: no suggestions and no picture unless a test says otherwise.
  http.get(`${API}/places/search`, () => ok([])),
  http.get(`${API}/places/image`, () => ok(null)),
  http.get(`${API}/favorites`, () => ok({ destinations: [], trips: [], maxFavorites: 100 })),
)
