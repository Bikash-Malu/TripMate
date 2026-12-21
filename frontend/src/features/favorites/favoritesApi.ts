import { apiClient, unwrap } from '@/services/apiClient'
import type { Favorites, TripOption } from './types'

export const favoritesApi = {
  // The caller's own trips (name order) for the "add a trip" dropdown; the API caps a page at 50.
  myTrips: async () => (await unwrap<{ items: TripOption[] }>(apiClient.get('/trips', { params: { sort: 'name_asc', pageSize: 50 } }))).items,
  list: () => unwrap<Favorites>(apiClient.get('/favorites')),
  addDestination: (name: string, note: string | null) => unwrap<Favorites>(apiClient.post('/favorites/destinations', { name, note })),
  addTrip: (tripId: string) => unwrap<Favorites>(apiClient.post(`/favorites/trips/${tripId}`)),
  remove: (id: string) => unwrap<Favorites>(apiClient.delete(`/favorites/${id}`)),
}
