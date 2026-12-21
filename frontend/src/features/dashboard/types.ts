export interface CurrencyAmount { currency: string; amount: number }
export interface UpcomingTrip { id: string; name: string; destination: string; startDate: string; endDate: string; daysUntilStart: number }
export interface FavoriteDestination { id: string; name: string }

export interface DashboardSummary {
  totalTrips: number
  upcomingTrips: number
  completedTrips: number
  totalTravelers: number
  totalPlannedBudget: CurrencyAmount[]
  totalActualExpenses: CurrencyAmount[]
  pendingContributions: CurrencyAmount[]
  upcomingTravelDates: UpcomingTrip[]
  favoriteDestinations: FavoriteDestination[]
}

export interface DashboardStatistics {
  monthlyTravel: { month: string; trips: number }[]
  budgetDistribution: { tripId: string; tripName: string; currency: string; amount: number }[]
  expenseCategories: { category: string; currency: string; amount: number }[]
  paymentStatus: { status: string; count: number }[]
}

export interface RecentActivity { type: string; message: string; occurredAtUtc: string; tripId: string | null }
