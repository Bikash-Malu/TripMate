import type { FieldPath, FieldValues, UseFormSetError } from 'react-hook-form'
import { toApiError } from '@/services/apiClient'

/**
 * Shows server-side validation errors next to their fields (the API keys them PascalCase, e.g. "EndDate").
 * Returns true if at least one error was placed on a field.
 */
export function applyServerFieldErrors<T extends FieldValues>(err: unknown, setError: UseFormSetError<T>, fields: readonly string[]): boolean {
  let placed = false
  for (const [key, messages] of Object.entries(toApiError(err).details ?? {})) {
    const field = key.charAt(0).toLowerCase() + key.slice(1)
    if (fields.includes(field) && messages[0]) {
      setError(field as FieldPath<T>, { message: messages[0] })
      placed = true
    }
  }
  return placed
}
