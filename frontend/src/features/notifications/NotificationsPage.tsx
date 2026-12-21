import { Bell, CheckCheck, ChevronLeft, ChevronRight, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { EmptyState } from '@/components/common/EmptyState'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToast } from '@/components/ui/toast'
import { formatDate, timeAgo } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { ROLE_LABEL } from '@/features/members/types'
import { PAGE_SIZE } from './notificationsApi'
import { useMyInvitations, useNotificationMutations, useNotifications } from './useNotifications'

export function NotificationsPage() {
  const toast = useToast()
  const navigate = useNavigate()
  const [page, setPage] = useState(1)
  const [unreadOnly, setUnreadOnly] = useState(false)
  const list = useNotifications(page, unreadOnly)
  const invitations = useMyInvitations()
  const { markRead, markAllRead, remove, accept, decline } = useNotificationMutations()
  const fail = (e: unknown) => toast.error(toApiError(e).message)

  const data = list.data
  const pages = data ? Math.max(1, Math.ceil(data.totalCount / PAGE_SIZE)) : 1
  const invites = invitations.data ?? []

  return (
    <>
      <PageHeader title="Notifications" description="Updates from your trips." actions={
        <Button variant="outline" disabled={!data || data.unreadCount === 0 || markAllRead.isPending}
          onClick={() => markAllRead.mutate(undefined, { onSuccess: () => toast.success('All marked as read.'), onError: fail })}>
          <CheckCheck className="size-4" aria-hidden /> Mark all as read</Button>} />

      {invites.length > 0 && (
        <Card className="mb-4">
          <CardHeader><CardTitle>Invitations for you ({invites.length})</CardTitle></CardHeader>
          <CardContent>
            <ul className="divide-y divide-border text-sm" aria-label="Invitations for you">
              {invites.map((i) => (
                <li key={i.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
                  <span className="grid gap-0.5">
                    <span className="font-medium">{i.tripName}</span>
                    <span className="text-muted-foreground">{i.destination} · {formatDate(i.startDate)} – {formatDate(i.endDate)}</span>
                    <span className="text-muted-foreground">{i.invitedByName} invited you as a {ROLE_LABEL[i.role]}</span>
                  </span>
                  <span className="flex gap-2">
                    <Button size="sm" disabled={accept.isPending || decline.isPending} aria-label={`Accept invitation to ${i.tripName}`}
                      onClick={() => accept.mutate(i.id, {
                        onSuccess: (r) => { toast.success(`You joined ${r.tripName}.`); void navigate(`/trips/${r.tripId}`) }, onError: fail,
                      })}>Accept</Button>
                    <Button size="sm" variant="outline" disabled={accept.isPending || decline.isPending} aria-label={`Decline invitation to ${i.tripName}`}
                      onClick={() => decline.mutate(i.id, { onSuccess: () => toast.success('Invitation declined.'), onError: fail })}>Decline</Button>
                  </span>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <div className="mb-3 flex gap-2" role="group" aria-label="Filter">
        <Button size="sm" variant={unreadOnly ? 'outline' : 'default'} aria-pressed={!unreadOnly} onClick={() => { setUnreadOnly(false); setPage(1) }}>All</Button>
        <Button size="sm" variant={unreadOnly ? 'default' : 'outline'} aria-pressed={unreadOnly} onClick={() => { setUnreadOnly(true); setPage(1) }}>
          Unread{data ? ` (${data.unreadCount})` : ''}</Button>
      </div>

      {list.isLoading && <div role="status" aria-label="Loading notifications" className="grid gap-2"><Skeleton className="h-14" /><Skeleton className="h-14" /><Skeleton className="h-14" /></div>}
      {list.isError && <ErrorState message="We could not load your notifications." onRetry={() => void list.refetch()} />}
      {data && data.items.length === 0 && (
        <EmptyState icon={Bell} title={unreadOnly ? 'Nothing unread' : 'No notifications yet'}
          description={unreadOnly ? 'You are all caught up.' : 'When something happens on one of your trips, you will see it here.'} />
      )}
      {data && data.items.length > 0 && (
        <>
          <ul className="grid gap-2" aria-label="Notifications">
            {data.items.map((n) => (
              <li key={n.id} className={`flex items-start justify-between gap-3 rounded-lg border border-border p-3 text-sm ${n.isRead ? 'bg-card' : 'bg-muted'}`}>
                <div className="grid gap-1">
                  <p className={n.isRead ? undefined : 'font-medium'}>
                    {!n.isRead && <span className="mr-1.5 inline-block size-2 rounded-full bg-primary align-middle" aria-hidden />}
                    {!n.isRead && <span className="sr-only">Unread: </span>}{n.message}</p>
                  <p className="flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
                    <time dateTime={n.createdAtUtc}>{timeAgo(n.createdAtUtc)}</time>
                    {n.tripId && <Link to={`/trips/${n.tripId}`} className="text-primary hover:underline" onClick={() => { if (!n.isRead) markRead.mutate(n.id) }}>Open {n.tripName ?? 'trip'}</Link>}
                  </p>
                </div>
                <span className="flex shrink-0 gap-1">
                  {!n.isRead && <Button size="sm" variant="ghost" aria-label="Mark as read" disabled={markRead.isPending} onClick={() => markRead.mutate(n.id, { onError: fail })}>
                    <CheckCheck className="size-3.5" aria-hidden /></Button>}
                  <Button size="sm" variant="ghost" aria-label="Dismiss notification" disabled={remove.isPending} onClick={() => remove.mutate(n.id, { onError: fail })}>
                    <Trash2 className="size-3.5" aria-hidden /></Button>
                </span>
              </li>
            ))}
          </ul>
          {pages > 1 && (
            <div className="mt-3 flex items-center justify-between text-sm">
              <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}><ChevronLeft className="size-4" aria-hidden /> Previous</Button>
              <span>Page {page} of {pages}</span>
              <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>Next <ChevronRight className="size-4" aria-hidden /></Button>
            </div>
          )}
        </>
      )}
    </>
  )
}
