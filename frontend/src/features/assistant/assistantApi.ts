import { apiClient, unwrap } from '@/services/apiClient'

export interface Turn { role: 'user' | 'assistant'; text: string }

export const assistantApi = {
  ask: (t: string, message: string, history: Turn[]) =>
    unwrap<{ reply: string }>(apiClient.post(`/trips/${t}/assistant`, { message, history })),
}
