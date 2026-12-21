export type TripStatus = 'Planning' | 'Upcoming' | 'Ongoing' | 'Completed' | 'Cancelled' | 'Archived'
export type TripAction = 'edit' | 'complete' | 'cancel' | 'archive' | 'restore' | 'delete'
export type StatusTransition = 'complete' | 'cancel' | 'archive' | 'restore'

export const GROUP_TYPES = ['Solo', 'Couple', 'Family', 'Friends', 'Business'] as const
export const STATUS_FILTERS = ['Upcoming', 'Ongoing', 'Completed', 'Cancelled', 'Archived'] as const
export const SORTS = [
  { value: 'start_desc', label: 'Start date (latest first)' },
  { value: 'start_asc', label: 'Start date (soonest first)' },
  { value: 'name_asc', label: 'Name (A–Z)' },
  { value: 'name_desc', label: 'Name (Z–A)' },
  { value: 'created_desc', label: 'Recently created' },
  { value: 'budget_desc', label: 'Budget (highest first)' },
] as const

export interface TripSummary {
  id: string
  name: string
  destination: string
  startDate: string
  endDate: string
  status: TripStatus
  groupType: string
  totalBudget: number
  currency: string
  memberCount: number
  yourRole: 'TripManager' | 'NormalUser'
  hasItinerary: boolean
}

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number }

export interface TripMember { userId: string; name: string; role: string; joinedAtUtc: string; isYou: boolean }
export interface TripActivity { type: string; message: string; occurredAtUtc: string; actorName: string | null }
export interface TripItinerarySummary { version: number; dayCount: number; estimatedTotal: number; outOfSync: boolean }

export interface TripDetail {
  id: string
  name: string
  destination: string
  startDate: string
  endDate: string
  status: TripStatus
  groupType: string
  totalBudget: number
  currency: string
  description: string | null
  durationDays: number
  daysUntilStart: number | null
  yourRole: 'TripManager' | 'NormalUser'
  availableActions: TripAction[]
  members: TripMember[]
  itinerary: TripItinerarySummary | null
  activity: TripActivity[]
}

export interface TripRequest {
  name: string
  destination: string
  startDate: string
  endDate: string
  groupType: string
  budget: number
  currency: string
  description: string | null
}

export interface TripListParams { search: string; status: string; sort: string; page: number }
