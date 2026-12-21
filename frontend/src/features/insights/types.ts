import type { Category } from '@/features/finance/types'

export interface DailySpend { date: string; amount: number }
export interface PersonSpend { userId: string; name: string; isMember: boolean; paid: number; share: number }
export interface ContributionProgress { target: number; paid: number; outstanding: number; peopleCount: number; paidInFullCount: number }
export interface TripAnalytics {
  tripId: string
  currency: string
  budget: number
  spent: number
  remaining: number
  itineraryEstimate: number
  expenseCount: number
  dayCount: number
  memberCount: number
  averagePerDay: number
  averagePerPerson: number
  byCategory: { category: Category; spent: number; allocated: number }[]
  byDate: DailySpend[]
  byPerson: PersonSpend[]
  contributions: ContributionProgress
}
