import { useQuery } from '@tanstack/react-query'
import { placesApi } from './placesApi'

const clean = (s: string) => s.trim().replace(/\s+/g, ' ')

/** Suggestions for what the user has typed. Waits for two characters; the caller debounces the text. */
export function usePlaceSearch(text: string) {
  const q = clean(text)
  return useQuery({
    queryKey: ['places', 'search', q.toLowerCase()],
    queryFn: ({ signal }) => placesApi.search(q, signal),
    enabled: q.length >= 2,
    staleTime: 10 * 60_000,
    retry: false,
  })
}

/** One picture for a place. A missing picture is normal (data is null), so it is never retried. */
export function usePlaceImage(text: string, enabled = true) {
  const q = clean(text)
  return useQuery({
    queryKey: ['places', 'image', q.toLowerCase()],
    queryFn: () => placesApi.image(q),
    enabled: enabled && q.length >= 2,
    staleTime: Infinity,
    gcTime: 60 * 60_000,
    retry: false,
  })
}
