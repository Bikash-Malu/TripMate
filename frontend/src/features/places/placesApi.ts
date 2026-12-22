import { apiClient, unwrap } from '@/services/apiClient'
import type { PlaceImage, PlaceSuggestion } from './types'

export const placesApi = {
  search: (q: string, signal?: AbortSignal) =>
    unwrap<PlaceSuggestion[]>(apiClient.get('/places/search', { params: { q }, ...(signal ? { signal } : {}) })),
  image: (q: string) => unwrap<PlaceImage | null>(apiClient.get('/places/image', { params: { q } })),
}
