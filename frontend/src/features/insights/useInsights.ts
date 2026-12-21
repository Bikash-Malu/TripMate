import { useQuery } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { insightsApi } from './insightsApi'

const noRetryWhenGone = (count: number, err: unknown) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2

export const useTripAnalytics = (t: string) => useQuery({ queryKey: ['trips', 'analytics', t], queryFn: () => insightsApi.analytics(t), enabled: !!t, retry: noRetryWhenGone })
