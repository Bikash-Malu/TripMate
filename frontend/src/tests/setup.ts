import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { tokenStore } from '@/services/tokenStore'
import { server } from './server'

// The first render in each file pays for module loading, which is slow when many test files run in parallel.
configure({ asyncUtilTimeout: 5000 })

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  cleanup()
  server.resetHandlers()
  tokenStore.set(null)
  localStorage.clear()
})
afterAll(() => server.close())

