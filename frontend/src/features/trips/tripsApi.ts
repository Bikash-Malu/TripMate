import { apiClient, unwrap } from '@/services/apiClient'
import type { Paged, StatusTransition, TripDetail, TripListParams, TripRequest, TripSummary } from './types'

export const PAGE_SIZE = 12

export const tripsApi = {
  list: (p: TripListParams) =>
    unwrap<Paged<TripSummary>>(apiClient.get('/trips', {
      // Empty filters are omitted so the server applies its defaults.
      params: { search: p.search || undefined, status: p.status || undefined, sort: p.sort || undefined, page: p.page, pageSize: PAGE_SIZE },
    })),
  get: (id: string) => unwrap<TripDetail>(apiClient.get(`/trips/${id}`)),
  create: (body: TripRequest) => unwrap<TripDetail>(apiClient.post('/trips', body)),
  update: (id: string, body: TripRequest) => unwrap<TripDetail>(apiClient.put(`/trips/${id}`, body)),
  changeStatus: (id: string, transition: StatusTransition) => unwrap<TripDetail>(apiClient.post(`/trips/${id}/${transition}`)),
  remove: async (id: string) => { await apiClient.delete(`/trips/${id}`) },
}
