import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useToast } from '@/components/ui/toast'
import { toApiError } from '@/services/apiClient'
import { dashboardKeys } from '@/features/dashboard/useDashboard'
import { plannerApi } from './plannerApi'
import type { DayLayout, ItemInput, Itinerary } from './types'

export const plannerKeys = {
  options: ['planner', 'options'] as const,
  itinerary: (tripId: string) => ['itinerary', tripId] as const,
}

export const usePlannerOptions = () =>
  useQuery({ queryKey: plannerKeys.options, queryFn: plannerApi.options, staleTime: Infinity })

export const useItineraryQuery = (tripId: string) =>
  useQuery({
    queryKey: plannerKeys.itinerary(tripId),
    queryFn: () => plannerApi.get(tripId),
    // A missing/forbidden trip will not appear on retry.
    retry: (count, err) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2,
  })

/** Every itinerary edit returns the full updated itinerary, which replaces the cached copy. */
export function useItineraryActions(tripId: string) {
  const qc = useQueryClient()
  const toast = useToast()
  const onSuccess = (data: Itinerary) => qc.setQueryData(plannerKeys.itinerary(tripId), data)
  const onError = (err: unknown) => toast.error(toApiError(err).message)

  const regenerate = useMutation({
    mutationFn: () => plannerApi.regenerate(tripId),
    onSuccess: (d) => { onSuccess(d); toast.success('Itinerary regenerated.') },
    onError,
  })
  const addItem = useMutation({
    mutationFn: (v: { dayId: string; body: ItemInput }) => plannerApi.addItem(tripId, v.dayId, v.body),
    onSuccess, onError,
  })
  const updateItem = useMutation({
    mutationFn: (v: { itemId: string; body: ItemInput }) => plannerApi.updateItem(tripId, v.itemId, v.body),
    onSuccess, onError,
  })
  const deleteItem = useMutation({ mutationFn: (itemId: string) => plannerApi.deleteItem(tripId, itemId), onSuccess, onError })
  const reorder = useMutation({ mutationFn: (days: DayLayout[]) => plannerApi.reorder(tripId, days), onSuccess, onError })

  const busy = [regenerate, addItem, updateItem, deleteItem, reorder].some((m) => m.isPending)
  return { regenerate, addItem, updateItem, deleteItem, reorder, busy }
}

export { dashboardKeys }
