import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios'
import type { AuthResponse } from '@/features/auth/types'
import { tokenStore } from './tokenStore'

export interface ApiError {
  code: string
  message: string
  details?: Record<string, string[]>
}
export interface ApiEnvelope<T> { success: boolean; data: T | null; error: ApiError | null }

const baseURL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5087/api'

/** withCredentials so the HttpOnly refresh cookie is sent to the API. */
export const apiClient = axios.create({ baseURL, withCredentials: true, headers: { 'Content-Type': 'application/json' } })
/** Interceptor-free client used for the refresh call itself (avoids refresh loops). */
const bareClient = axios.create({ baseURL, withCredentials: true })

export const isApiError = (e: unknown): e is ApiError =>
  typeof e === 'object' && e !== null && !(e instanceof Error) && 'code' in e && 'message' in e && typeof (e as ApiError).message === 'string'

/** Normalises any failure into an ApiError so UI code never inspects raw Axios errors. Safe to call on an ApiError. */
export function toApiError(err: unknown): ApiError {
  if (isApiError(err)) return err
  if (err instanceof AxiosError) {
    const envelope = err.response?.data as ApiEnvelope<unknown> | undefined
    if (envelope?.error) return envelope.error
    if (err.response?.status === 429) return { code: 'rate_limited', message: 'Too many requests. Please try again later.' }
    if (!err.response) return { code: 'network_error', message: 'Cannot reach the server. Check your connection.' }
  }
  return { code: 'unknown', message: 'An unexpected error occurred.' }
}

/** Unwraps the standard envelope, throwing an ApiError on failure. */
export async function unwrap<T>(request: Promise<{ data: ApiEnvelope<T> }>): Promise<T> {
  try {
    const { data } = await request
    if (!data.success || data.data === null) throw data.error ?? { code: 'unknown', message: 'Empty response.' }
    return data.data
  } catch (err) {
    if (err instanceof AxiosError) throw toApiError(err)
    throw err
  }
}

let refreshInFlight: Promise<AuthResponse | null> | null = null

/**
 * Exchanges the refresh cookie for a new session. Single-flight: concurrent callers (React StrictMode
 * double-mount, parallel 401s) share one request, because refresh tokens rotate and a second use of the
 * same token would be treated as theft by the server.
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshInFlight ??= bareClient
    .post<ApiEnvelope<AuthResponse>>('/auth/refresh')
    .then(({ data }) => {
      const session = data.data
      tokenStore.set(session?.accessToken ?? null)
      return session
    })
    .catch(() => {
      tokenStore.set(null)
      return null
    })
    .finally(() => { refreshInFlight = null })
  return refreshInFlight
}

apiClient.interceptors.request.use((config) => {
  const token = tokenStore.get()
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

type RetriableConfig = InternalAxiosRequestConfig & { _retried?: boolean }
const NO_REFRESH_PATHS = ['/auth/login', '/auth/register', '/auth/refresh', '/auth/forgot-password', '/auth/reset-password']

apiClient.interceptors.response.use(
  (res) => res,
  async (error: unknown) => {
    if (!(error instanceof AxiosError) || error.response?.status !== 401 || !error.config) throw error
    const config = error.config as RetriableConfig
    if (config._retried || NO_REFRESH_PATHS.some((p) => config.url?.startsWith(p))) throw error

    config._retried = true

    // Another request already rotated the session since this one was sent: retry with the current token.
    const current = tokenStore.get()
    if (current && config.headers.Authorization !== `Bearer ${current}`) {
      config.headers.Authorization = `Bearer ${current}`
      return apiClient(config)
    }

    const session = await refreshSession()
    if (!session) {
      tokenStore.notifySessionLost()
      throw error
    }
    config.headers.Authorization = `Bearer ${session.accessToken}`
    return apiClient(config)
  },
)

