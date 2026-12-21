import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { tripKeys } from '@/features/trips/useTrips'
import { expensesApi } from './expensesApi'
import type { ExpenseRequest, Expenses, SettlementSummary } from './types'

export const expenseKeys = {
  list: (t: string) => ['trips', 'expenses', t] as const,
  settlement: (t: string) => ['trips', 'settlement', t] as const,
}
const noRetryWhenGone = (count: number, err: unknown) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2

export const useExpenses = (t: string) => useQuery({ queryKey: expenseKeys.list(t), queryFn: () => expensesApi.list(t), enabled: !!t, retry: noRetryWhenGone })
export const useSettlement = (t: string) => useQuery({ queryKey: expenseKeys.settlement(t), queryFn: () => expensesApi.settlement(t), enabled: !!t, retry: noRetryWhenGone })

/** An expense changes who owes whom, the trip's activity and the dashboard, so all of those are refreshed. */
export function useExpenseMutations(t: string) {
  const qc = useQueryClient()
  const touched = () => {
    void qc.invalidateQueries({ queryKey: expenseKeys.settlement(t) })
    void qc.invalidateQueries({ queryKey: tripKeys.detail(t) })
    void qc.invalidateQueries({ queryKey: ['dashboard'] })
  }
  const applyExpenses = (e: Expenses) => { qc.setQueryData(expenseKeys.list(t), e); touched() }
  const applySettlement = (s: SettlementSummary) => {
    qc.setQueryData(expenseKeys.settlement(t), s)
    void qc.invalidateQueries({ queryKey: tripKeys.detail(t) })
  }

  const create = useMutation({ mutationFn: (b: ExpenseRequest) => expensesApi.create(t, b), onSuccess: applyExpenses })
  const update = useMutation({ mutationFn: (v: { id: string; body: ExpenseRequest }) => expensesApi.update(t, v.id, v.body), onSuccess: applyExpenses })
  const remove = useMutation({ mutationFn: (id: string) => expensesApi.remove(t, id), onSuccess: applyExpenses })
  const record = useMutation({ mutationFn: (b: Parameters<typeof expensesApi.record>[1]) => expensesApi.record(t, b), onSuccess: applySettlement })
  const voidSettlement = useMutation({ mutationFn: (id: string) => expensesApi.voidSettlement(t, id), onSuccess: applySettlement })
  return { create, update, remove, record, voidSettlement }
}
