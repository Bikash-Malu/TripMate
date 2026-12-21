import type { TripStatus } from '@/features/trips/types'

export interface FavoriteDestination { id: string; name: string; note: string | null; addedAtUtc: string }
/** `id` is the favorite's id (to remove it); `tripId` is the trip. */
export interface FavoriteTrip { id: string; tripId: string; name: string; destination: string; startDate: string; endDate: string; status: TripStatus }
export interface TripOption { id: string; name: string; destination: string }
export interface Favorites { destinations: FavoriteDestination[]; trips: FavoriteTrip[]; maxFavorites: number }
