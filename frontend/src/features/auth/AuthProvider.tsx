import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { refreshSession } from '@/services/apiClient'
import { tokenStore } from '@/services/tokenStore'
import { authApi, type RegisterInput } from './authApi'
import type { AuthResponse, User } from './types'

type Status = 'loading' | 'authenticated' | 'anonymous'

interface AuthContextValue {
  status: Status
  user: User | null
  login: (email: string, password: string) => Promise<void>
  register: (input: RegisterInput) => Promise<void>
  logout: () => Promise<void>
  setUser: (user: User) => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>('loading')
  const [user, setUser] = useState<User | null>(null)

  const apply = useCallback((session: AuthResponse) => {
    tokenStore.set(session.accessToken)
    setUser(session.user)
    setStatus('authenticated')
  }, [])

  const clear = useCallback(() => {
    tokenStore.set(null)
    setUser(null)
    setStatus('anonymous')
  }, [])

  // Restore the session from the HttpOnly refresh cookie on first load.
  useEffect(() => {
    let cancelled = false
    void refreshSession().then((session) => {
      if (cancelled) return
      if (session) apply(session)
      else clear()
    })
    return () => { cancelled = true }
  }, [apply, clear])

  useEffect(() => {
    tokenStore.setSessionLostHandler(clear)
    return () => tokenStore.setSessionLostHandler(null)
  }, [clear])

  const value = useMemo<AuthContextValue>(() => ({
    status,
    user,
    login: async (email, password) => apply(await authApi.login({ email, password })),
    register: async (input) => apply(await authApi.register(input)),
    logout: async () => {
      try { await authApi.logout() } finally { clear() }
    },
    setUser,
  }), [status, user, apply, clear])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used within AuthProvider')
  return ctx
}
