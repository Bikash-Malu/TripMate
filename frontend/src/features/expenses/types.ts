import type { Category } from '@/features/finance/types'

export interface ExpenseShare { userId: string; name: string; amount: number }
export interface Expense {
  id: string
  title: string
  category: Category
  amount: number
  paidOn: string
  paidById: string
  paidByName: string
  note: string | null
  recordedByName: string
  shares: ExpenseShare[]
  canEdit: boolean
}
export interface CategorySpend { category: Category; spent: number; allocated: number }
export interface Expenses {
  tripId: string
  currency: string
  total: number
  expenses: Expense[]
  byCategory: CategorySpend[]
  isOpen: boolean
}
export type SplitMode = 'Equal' | 'Exact'
export interface ExpenseRequest {
  title: string
  category: Category
  amount: number
  paidOn: string
  paidById: string
  note: string | null
  splitMode: SplitMode
  participants: { userId: string; amount?: number }[]
}

export interface Balance { userId: string; name: string; isYou: boolean; isMember: boolean; paid: number; owed: number; net: number }
export interface Transfer { fromUserId: string; fromName: string; toUserId: string; toName: string; amount: number }
export interface Settlement {
  id: string
  fromUserId: string
  fromName: string
  toUserId: string
  toName: string
  amount: number
  paidOn: string
  note: string | null
  recordedByName: string
  canVoid: boolean
}
export interface SettlementSummary {
  tripId: string
  currency: string
  balances: Balance[]
  transfers: Transfer[]
  settlements: Settlement[]
  isSettled: boolean
  isOpen: boolean
}
