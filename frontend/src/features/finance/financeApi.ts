import { apiClient, unwrap } from '@/services/apiClient'
import type { Budget, Category, Contributions } from './types'

const base = (t: string) => `/trips/${t}`

export const financeApi = {
  budget: (t: string) => unwrap<Budget>(apiClient.get(`${base(t)}/budget`)),
  setBudget: (t: string, allocations: { category: Category; amount: number }[]) =>
    unwrap<Budget>(apiClient.put(`${base(t)}/budget`, { allocations })),
  contributions: (t: string) => unwrap<Contributions>(apiClient.get(`${base(t)}/contributions`)),
  splitEqually: (t: string) => unwrap<Contributions>(apiClient.post(`${base(t)}/contributions/split-equally`)),
  setTarget: (t: string, userId: string, target: number) =>
    unwrap<Contributions>(apiClient.put(`${base(t)}/contributions/${userId}`, { target })),
  pay: (t: string, userId: string, body: { amount: number; paidOn: string; note: string | null }) =>
    unwrap<Contributions>(apiClient.post(`${base(t)}/contributions/${userId}/payments`, body)),
  voidPayment: (t: string, userId: string, paymentId: string) =>
    unwrap<Contributions>(apiClient.delete(`${base(t)}/contributions/${userId}/payments/${paymentId}`)),
}
