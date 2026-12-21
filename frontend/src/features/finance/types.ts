export const CATEGORIES = ['Accommodation', 'Transportation', 'Food', 'Shopping', 'Activities', 'Tickets', 'Other'] as const
export type Category = (typeof CATEGORIES)[number]

export interface Allocation { category: Category; amount: number; percentOfBudget: number }
export interface Budget {
  tripId: string
  currency: string
  totalBudget: number
  allocated: number
  unallocated: number
  allocations: Allocation[]
  canManage: boolean
}

export type ContributionStatus = 'NotSet' | 'Pending' | 'PartiallyPaid' | 'Paid'
export interface Payment { id: string; amount: number; paidOn: string; note: string | null; recordedByName: string; recordedAtUtc: string }
export interface Contribution {
  userId: string
  name: string
  isYou: boolean
  isSet: boolean
  target: number
  paid: number
  outstanding: number
  status: ContributionStatus
  payments: Payment[]
}
export interface Contributions {
  tripId: string
  currency: string
  totalBudget: number
  members: Contribution[]
  totalTarget: number
  totalPaid: number
  totalOutstanding: number
  isOpen: boolean
  canManage: boolean
}
