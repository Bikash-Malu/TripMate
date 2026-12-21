import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { plannerKeys } from '@/features/planner/useItinerary'
import { tripsApi } from './tripsApi'
import type { StatusTransition, TripDetail, TripListParams, TripRequest } from './types'

export const tripKeys = {
  all: ['trips'] as const,
  list: (p: TripListParams) => ['trips', 'list', p] as const,
  detail: (id: string) => ['trips', 'detail', id] as const,
}

// Missing/forbidden trips will not appear on retry.
const noRetryWhenGone = (count: number, err: unknown) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2

export const useTripsList = (params: TripListParams) =>
  useQuery({ queryKey: tripKeys.list(params), queryFn: () => tripsApi.list(params), placeholderData: keepPreviousData })

export const useTrip = (id: string, enabled = true) =>
  useQuery({ queryKey: tripKeys.detail(id), queryFn: () => tripsApi.get(id), enabled: enabled && !!id, retry: noRetryWhenGone })

/** Anything that changes a trip also changes lists, the dashboard and possibly the itinerary, so those are refreshed. */
export function useTripMutations(id?: string) {
  const qc = useQueryClient()
  const refresh = (trip?: TripDetail) => {
    if (trip) qc.setQueryData(tripKeys.detail(trip.id), trip)
    void qc.invalidateQueries({ queryKey: ['trips', 'list'] })
    void qc.invalidateQueries({ queryKey: ['dashboard'] })
  }

  const create = useMutation({ mutationFn: (body: TripRequest) => tripsApi.create(body), onSuccess: refresh })
  const update = useMutation({
    mutationFn: (body: TripRequest) => tripsApi.update(id!, body),
    onSuccess: (trip) => { refresh(trip); void qc.invalidateQueries({ queryKey: plannerKeys.itinerary(trip.id) }) },
  })
  const changeStatus = useMutation({
    mutationFn: (t: StatusTransition) => tripsApi.changeStatus(id!, t),
    onSuccess: refresh,
  })
  const remove = useMutation({
    mutationFn: () => tripsApi.remove(id!),
    onSuccess: () => {
      qc.removeQueries({ queryKey: tripKeys.detail(id!) })
      qc.removeQueries({ queryKey: plannerKeys.itinerary(id!) })
      refresh()
    },
  })
  return { create, update, changeStatus, remove }
}
