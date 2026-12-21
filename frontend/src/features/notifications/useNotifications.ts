import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { notificationsApi } from './notificationsApi'

export const notificationKeys = {
  all: ['notifications'] as const,
  list: (page: number, unreadOnly: boolean) => ['notifications', 'list', page, unreadOnly] as const,
  unread: ['notifications', 'unread'] as const,
  invitations: ['notifications', 'invitations'] as const,
}

/** The header badge. Checked again every minute so a new notification shows up without a reload. */
export const useUnreadCount = (enabled = true) =>
  useQuery({ queryKey: notificationKeys.unread, queryFn: notificationsApi.unreadCount, enabled, refetchInterval: 60_000, retry: false })

export const useNotifications = (page: number, unreadOnly: boolean) =>
  useQuery({ queryKey: notificationKeys.list(page, unreadOnly), queryFn: () => notificationsApi.list(page, unreadOnly), placeholderData: keepPreviousData })

export const useMyInvitations = () => useQuery({ queryKey: notificationKeys.invitations, queryFn: notificationsApi.invitations })

export function useNotificationMutations() {
  const qc = useQueryClient()
  const refresh = () => void qc.invalidateQueries({ queryKey: notificationKeys.all })
  const markRead = useMutation({ mutationFn: notificationsApi.markRead, onSuccess: refresh })
  const markAllRead = useMutation({ mutationFn: notificationsApi.markAllRead, onSuccess: refresh })
  const remove = useMutation({ mutationFn: notificationsApi.remove, onSuccess: refresh })
  const accept = useMutation({
    mutationFn: notificationsApi.acceptInvitation,
    onSuccess: () => { refresh(); void qc.invalidateQueries({ queryKey: ['trips'] }); void qc.invalidateQueries({ queryKey: ['dashboard'] }) },
  })
  const decline = useMutation({ mutationFn: notificationsApi.declineInvitation, onSuccess: refresh })
  return { markRead, markAllRead, remove, accept, decline }
}
