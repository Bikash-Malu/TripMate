import { useState } from 'react'
import { toApiError } from '@/services/apiClient'

/** Holds a user-facing message for the last failed submit. */
export function useServerError() {
  const [message, setMessage] = useState<string | null>(null)
  return {
    message,
    clear: () => setMessage(null),
    capture: (err: unknown) => setMessage(toApiError(err).message),
  }
}
