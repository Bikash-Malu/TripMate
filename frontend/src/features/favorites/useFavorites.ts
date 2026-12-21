import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { favoritesApi } from './favoritesApi'
import type { Favorites } from './types'

export const favoriteKeys = { all: ['favorites'] as const }

export const useFavorites = () => useQuery({ queryKey: favoriteKeys.all, queryFn: favoritesApi.list })

export const useMyTrips = () => useQuery({ queryKey: ['trips', 'options'], queryFn: favoritesApi.myTrips })

export function useFavoriteMutations() {
  const qc = useQueryClient()
  const apply = (f: Favorites) => {
    qc.setQueryData(favoriteKeys.all, f)
    void qc.invalidateQueries({ queryKey: ['dashboard'] }) // the dashboard shows saved destinations
  }
  const addDestination = useMutation({ mutationFn: (v: { name: string; note: string | null }) => favoritesApi.addDestination(v.name, v.note), onSuccess: apply })
  const addTrip = useMutation({ mutationFn: (tripId: string) => favoritesApi.addTrip(tripId), onSuccess: apply })
  const remove = useMutation({ mutationFn: (id: string) => favoritesApi.remove(id), onSuccess: apply })
  return { addDestination, addTrip, remove }
}
