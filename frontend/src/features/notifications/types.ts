import type { MemberRole } from '@/features/members/types'

export interface AppNotification { id: string; type: string; message: string; tripId: string | null; tripName: string | null; createdAtUtc: string; isRead: boolean }
export interface NotificationList { items: AppNotification[]; page: number; pageSize: number; totalCount: number; unreadCount: number }
export interface MyInvitation {
  id: string
  tripName: string
  destination: string
  startDate: string
  endDate: string
  invitedByName: string
  role: MemberRole
  expiresAtUtc: string
}
