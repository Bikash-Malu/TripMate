import { Star } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { useToast } from '@/components/ui/toast'
import { toApiError } from '@/services/apiClient'
import { useFavoriteMutations, useFavorites } from './useFavorites'

/** Star/unstar a trip. Hidden until the favorites have loaded so it never shows the wrong state. */
export function FavoriteTripButton({ tripId }: { tripId: string }) {
  const toast = useToast()
  const favorites = useFavorites()
  const { addTrip, remove } = useFavoriteMutations()
  if (!favorites.data) return null
  const existing = favorites.data.trips.find((t) => t.tripId === tripId)
  const busy = addTrip.isPending || remove.isPending
  const fail = (e: unknown) => toast.error(toApiError(e).message)

  return (
    <Button variant="outline" disabled={busy} aria-pressed={!!existing}
      aria-label={existing ? 'Remove trip from favorites' : 'Add trip to favorites'}
      onClick={() => existing
        ? remove.mutate(existing.id, { onSuccess: () => toast.success('Removed from favorites.'), onError: fail })
        : addTrip.mutate(tripId, { onSuccess: () => toast.success('Added to favorites.'), onError: fail })}>
      <Star className={existing ? 'size-4 fill-current' : 'size-4'} aria-hidden /> {existing ? 'Favorited' : 'Favorite'}
    </Button>
  )
}
