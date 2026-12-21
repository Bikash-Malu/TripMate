import type { Itinerary, ItineraryItem, PlannerOptions } from './types'

export const plannerOptions: PlannerOptions = {
  interests: ['Culture', 'Food', 'Nature', 'History'],
  paces: ['Relaxed', 'Moderate', 'Packed'],
  accommodationLevels: ['Budget', 'MidRange', 'Luxury'],
  groupTypes: ['Solo', 'Couple', 'Family', 'Friends', 'Business'],
  itemTypes: ['Attraction', 'Food', 'Accommodation', 'Transport', 'Activity', 'Other'],
  maxDays: 14,
  maxTravelers: 20,
}

export const item = (over: Partial<ItineraryItem> & Pick<ItineraryItem, 'id' | 'name'>): ItineraryItem => ({
  type: 'Attraction', description: null, startTime: '09:00', durationMinutes: 60, estimatedCost: 200, address: null, ...over,
})

export const itinerary = (over: Partial<Itinerary> = {}): Itinerary => ({
  tripId: 'trip-1', tripName: 'Pink City Escape', destination: 'Jaipur, India', startDate: '2099-03-10', endDate: '2099-03-11',
  currency: 'INR', budget: 50000, summary: 'Two days in Jaipur.', source: 'gemini', version: 1,
  generatedAtUtc: '2099-01-01T00:00:00Z', estimatedTotal: 1200, overBudget: false, yourRole: 'TripManager', outOfSync: false,
  days: [
    {
      id: 'day-1', dayNumber: 1, date: '2099-03-10', title: 'Old city', notes: null, estimatedCost: 700,
      items: [
        item({ id: 'a', name: 'Hawa Mahal', address: 'Hawa Mahal Rd, Jaipur' }),
        item({ id: 'b', name: 'Mystery Cafe', type: 'Food', estimatedCost: 500 }),
      ],
    },
    {
      id: 'day-2', dayNumber: 2, date: '2099-03-11', title: 'Forts', notes: null, estimatedCost: 500,
      items: [
        item({ id: 'c', name: 'Amber Fort', estimatedCost: 300 }),
        item({ id: 'd', name: 'Taxi', type: 'Transport', estimatedCost: 200 }),
      ],
    },
  ],
  ...over,
})
