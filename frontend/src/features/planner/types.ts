export type ItemType = 'Attraction' | 'Food' | 'Accommodation' | 'Transport' | 'Activity' | 'Other'

export interface PlannerOptions {
  interests: string[]
  paces: string[]
  accommodationLevels: string[]
  groupTypes: string[]
  itemTypes: ItemType[]
  maxDays: number
  maxTravelers: number
}

export interface GenerateRequest {
  destination: string
  startDate: string
  endDate: string
  budget: number
  currency: string
  groupType: string
  travelers: number
  interests: string[]
  pace: string
  accommodation: string
  notes: string | null
}

export interface ItineraryItem {
  id: string
  type: ItemType
  name: string
  description: string | null
  startTime: string | null
  durationMinutes: number | null
  estimatedCost: number
  address: string | null
}

export interface ItineraryDay {
  id: string
  dayNumber: number
  date: string
  title: string
  notes: string | null
  estimatedCost: number
  items: ItineraryItem[]
}

export interface Itinerary {
  tripId: string
  tripName: string
  destination: string
  startDate: string
  endDate: string
  currency: string
  budget: number
  summary: string
  source: string
  version: number
  generatedAtUtc: string
  estimatedTotal: number
  overBudget: boolean
  yourRole: 'TripManager' | 'NormalUser'
  outOfSync: boolean
  days: ItineraryDay[]
}

export interface ItemInput {
  type: ItemType
  name: string
  description: string | null
  startTime: string | null
  durationMinutes: number | null
  estimatedCost: number
  address: string | null
}

export interface DayLayout { dayId: string; itemIds: string[] }

export const ITEM_TYPES: ItemType[] = ['Attraction', 'Food', 'Accommodation', 'Transport', 'Activity', 'Other']
