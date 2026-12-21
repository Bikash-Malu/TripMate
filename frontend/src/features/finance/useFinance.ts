import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { tripKeys } from '@/features/trips/useTrips'
import { financeApi } from './financeApi'
import type { Category, Contributions } from './types'

export const financeKeys = {
  budget: (t: string) => ['trips', 'budget', t] as const,
  contributions: (t: string) => ['trips', 'contributions', t] as const,
}

const noRetryWhenGone = (count: number, err: unknown) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2

export const useBudget = (t: string) => useQuery({ queryKey: financeKeys.budget(t), queryFn: () => financeApi.budget(t), enabled: !!t, retry: noRetryWhenGone })
export const useContributions = (t: string) =>
  useQuery({ queryKey: financeKeys.contributions(t), queryFn: () => financeApi.contributions(t), enabled: !!t, retry: noRetryWhenGone })

/** Money changes also touch the trip's activity log and the dashboard (what you still owe). */
export function useFinanceMutations(t: string) {
  const qc = useQueryClient()
  const touched = () => {
    void qc.invalidateQueries({ queryKey: tripKeys.detail(t) })
    void qc.invalidateQueries({ queryKey: ['dashboard'] })
  }
  const applyContributions = (c: Contributions) => { qc.setQueryData(financeKeys.contributions(t), c); touched() }

  const setBudget = useMutation({
    mutationFn: (a: { category: Category; amount: number }[]) => financeApi.setBudget(t, a),
    onSuccess: (b) => { qc.setQueryData(financeKeys.budget(t), b); touched() },
  })
  const splitEqually = useMutation({ mutationFn: () => financeApi.splitEqually(t), onSuccess: applyContributions })
  const setTarget = useMutation({ mutationFn: (v: { userId: string; target: number }) => financeApi.setTarget(t, v.userId, v.target), onSuccess: applyContributions })
  const pay = useMutation({
    mutationFn: (v: { userId: string; amount: number; paidOn: string; note: string | null }) => financeApi.pay(t, v.userId, v),
    onSuccess: applyContributions,
  })
  const voidPayment = useMutation({
    mutationFn: (v: { userId: string; paymentId: string }) => financeApi.voidPayment(t, v.userId, v.paymentId),
    onSuccess: applyContributions,
  })
  return { setBudget, splitEqually, setTarget, pay, voidPayment }
}
