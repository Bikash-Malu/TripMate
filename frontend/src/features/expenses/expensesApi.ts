import { apiClient, unwrap } from '@/services/apiClient'
import type { ExpenseRequest, Expenses, SettlementSummary } from './types'

export const expensesApi = {
  list: (t: string) => unwrap<Expenses>(apiClient.get(`/trips/${t}/expenses`)),
  create: (t: string, body: ExpenseRequest) => unwrap<Expenses>(apiClient.post(`/trips/${t}/expenses`, body)),
  update: (t: string, id: string, body: ExpenseRequest) => unwrap<Expenses>(apiClient.put(`/trips/${t}/expenses/${id}`, body)),
  remove: (t: string, id: string) => unwrap<Expenses>(apiClient.delete(`/trips/${t}/expenses/${id}`)),
  settlement: (t: string) => unwrap<SettlementSummary>(apiClient.get(`/trips/${t}/settlement`)),
  record: (t: string, body: { fromUserId: string; toUserId: string; amount: number; paidOn: string; note: string | null }) =>
    unwrap<SettlementSummary>(apiClient.post(`/trips/${t}/settlement/payments`, body)),
  voidSettlement: (t: string, id: string) => unwrap<SettlementSummary>(apiClient.delete(`/trips/${t}/settlement/payments/${id}`)),
}
