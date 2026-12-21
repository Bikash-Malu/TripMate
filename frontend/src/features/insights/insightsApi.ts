import { apiClient, unwrap } from '@/services/apiClient'
import type { TripAnalytics } from './types'

export const insightsApi = {
  analytics: (t: string) => unwrap<TripAnalytics>(apiClient.get(`/trips/${t}/analytics`)),
}
