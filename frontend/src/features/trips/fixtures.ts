import type { TripMembers } from '@/features/members/types'
import type { Paged, TripDetail, TripSummary } from './types'

export const summary = (over: Partial<TripSummary> & Pick<TripSummary, 'id' | 'name'>): TripSummary => ({
  destination: 'Goa, India', startDate: '2099-03-10', endDate: '2099-03-14', status: 'Upcoming', groupType: 'Friends',
  totalBudget: 40000, currency: 'INR', memberCount: 1, yourRole: 'TripManager', hasItinerary: false, ...over,
})

export const page = (items: TripSummary[], over: Partial<Paged<TripSummary>> = {}): Paged<TripSummary> => ({
  items, page: 1, pageSize: 12, totalCount: items.length, totalPages: 1, ...over,
})

export const detail = (over: Partial<TripDetail> = {}): TripDetail => ({
  id: 'trip-1', name: 'Goa Getaway', destination: 'Goa, India', startDate: '2099-03-10', endDate: '2099-03-14', status: 'Upcoming',
  groupType: 'Friends', totalBudget: 40000, currency: 'INR', description: 'Beach time', durationDays: 5, daysUntilStart: 30,
  yourRole: 'TripManager', availableActions: ['edit', 'cancel', 'delete'],
  members: [
    { userId: 'u1', name: 'Ann Lee', role: 'TripManager', joinedAtUtc: '2099-01-01T00:00:00Z', isYou: true },
    { userId: 'u2', name: 'Raj Patel', role: 'NormalUser', joinedAtUtc: '2099-01-02T00:00:00Z', isYou: false },
  ],
  itinerary: null,
  activity: [{ type: 'trip_created', message: 'Trip "Goa Getaway" was created', occurredAtUtc: new Date().toISOString(), actorName: 'Ann Lee' }],
  ...over,
})

/** The dedicated members payload that matches a trip's own member list. */
export const membersOf = (t: TripDetail, over: Partial<TripMembers> = {}): TripMembers => ({
  members: t.members, invitations: [], canManage: t.yourRole === 'TripManager', maxMembers: 50, ...over,
})
