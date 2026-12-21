import { apiClient, unwrap } from '@/services/apiClient'
import type { DayLayout, GenerateRequest, ItemInput, Itinerary, PlannerOptions } from './types'

const base = (tripId: string) => `/trips/${tripId}/itinerary`
// Generation calls an AI model and many Places lookups, so it is given far longer than the default.
const SLOW = { timeout: 180_000 }

export const plannerApi = {
  options: () => unwrap<PlannerOptions>(apiClient.get('/planner/options')),
  generate: (body: GenerateRequest) => unwrap<Itinerary>(apiClient.post('/planner/generate', body, SLOW)),
  get: (tripId: string) => unwrap<Itinerary>(apiClient.get(base(tripId))),
  regenerate: (tripId: string) => unwrap<Itinerary>(apiClient.post(`${base(tripId)}/regenerate`, undefined, SLOW)),
  addItem: (tripId: string, dayId: string, body: ItemInput) =>
    unwrap<Itinerary>(apiClient.post(`${base(tripId)}/days/${dayId}/items`, body)),
  updateItem: (tripId: string, itemId: string, body: ItemInput) =>
    unwrap<Itinerary>(apiClient.put(`${base(tripId)}/items/${itemId}`, body)),
  deleteItem: (tripId: string, itemId: string) => unwrap<Itinerary>(apiClient.delete(`${base(tripId)}/items/${itemId}`)),
  reorder: (tripId: string, days: DayLayout[]) => unwrap<Itinerary>(apiClient.put(`${base(tripId)}/order`, { days })),
}
