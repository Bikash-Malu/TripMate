import { apiClient, unwrap } from '@/services/apiClient'
import type { MyInvitation, NotificationList } from './types'

export const PAGE_SIZE = 15

export const notificationsApi = {
  list: (page: number, unreadOnly: boolean) => unwrap<NotificationList>(apiClient.get('/notifications', { params: { page, pageSize: PAGE_SIZE, unreadOnly } })),
  unreadCount: async () => (await unwrap<{ count: number }>(apiClient.get('/notifications/unread-count'))).count,
  markRead: async (id: string) => { await apiClient.post(`/notifications/${id}/read`) },
  markAllRead: async () => { await apiClient.post('/notifications/read-all') },
  remove: async (id: string) => { await apiClient.delete(`/notifications/${id}`) },
  invitations: () => unwrap<MyInvitation[]>(apiClient.get('/invitations')),
  acceptInvitation: (id: string) => unwrap<{ tripId: string; tripName: string }>(apiClient.post(`/invitations/${id}/accept`)),
  declineInvitation: async (id: string) => { await apiClient.post(`/invitations/${id}/decline`) },
}
