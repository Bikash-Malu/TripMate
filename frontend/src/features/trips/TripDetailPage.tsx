import { AlertTriangle, Archive, CalendarDays, CheckCircle2, Pencil, RotateCcw, Trash2, XCircle } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToast } from '@/components/ui/toast'
import { formatDate, formatMoney, timeAgo } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { FavoriteTripButton } from '@/features/favorites/FavoriteTripButton'
import { MembersPanel } from '@/features/members/MembersPanel'
import { StatusBadge } from './StatusBadge'
import type { StatusTransition, TripDetail } from './types'
import { useTrip, useTripMutations } from './useTrips'

type Confirm = 'cancel' | 'delete' | null

const DONE: Record<StatusTransition, string> = {
  complete: 'Trip marked as completed.', cancel: 'Trip cancelled.', archive: 'Trip archived.', restore: 'Trip restored.',
}

export function TripDetailPage() {
  const { tripId = '' } = useParams()
  const navigate = useNavigate()
  const toast = useToast()
  const query = useTrip(tripId)
  const { changeStatus, remove } = useTripMutations(tripId)
  const [confirm, setConfirm] = useState<Confirm>(null)

  if (query.isLoading)
    return <div role="status" aria-label="Loading trip" className="grid gap-4"><Skeleton className="h-10 w-72" /><Skeleton className="h-40" /><Skeleton className="h-40" /></div>
  if (query.isError || !query.data) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(query.error).code)
    return (
      <div className="grid gap-4">
        <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load this trip.'}
          {...(gone ? {} : { onRetry: () => void query.refetch() })} />
        <Link to="/trips" className={buttonVariants({ variant: 'outline' })}>Back to my trips</Link>
      </div>
    )
  }

  const t = query.data
  const can = (a: string) => t.availableActions.includes(a as never)
  const busy = changeStatus.isPending || remove.isPending
  const run = (transition: StatusTransition) => {
    setConfirm(null)
    changeStatus.mutate(transition, {
      onSuccess: () => toast.success(DONE[transition]),
      onError: (e) => toast.error(toApiError(e).message),
    })
  }
  const doDelete = () => remove.mutate(undefined, {
    onSuccess: () => { toast.success('Trip deleted.'); void navigate('/trips', { replace: true }) },
    onError: (e) => { setConfirm(null); toast.error(toApiError(e).message) },
  })

  return (
    <>
      <PageHeader
        title={t.name}
        description={t.destination}
        actions={<div className="flex items-center gap-2"><FavoriteTripButton tripId={t.id} /><StatusBadge status={t.status} /></div>}
      />

      {t.availableActions.length > 0 && (
        <div className="mb-4 flex flex-wrap gap-2" role="group" aria-label="Trip actions">
          {can('edit') && <Link to={`/trips/${t.id}/edit`} className={buttonVariants({ variant: 'outline' })}><Pencil className="size-4" aria-hidden /> Edit</Link>}
          {can('complete') && <Button variant="outline" disabled={busy} onClick={() => run('complete')}><CheckCircle2 className="size-4" aria-hidden /> Mark completed</Button>}
          {can('restore') && <Button variant="outline" disabled={busy} onClick={() => run('restore')}><RotateCcw className="size-4" aria-hidden /> Restore</Button>}
          {can('archive') && <Button variant="outline" disabled={busy} onClick={() => run('archive')}><Archive className="size-4" aria-hidden /> Archive</Button>}
          {can('cancel') && <Button variant="outline" disabled={busy} onClick={() => setConfirm('cancel')}><XCircle className="size-4" aria-hidden /> Cancel trip</Button>}
          {can('delete') && <Button variant="ghost" disabled={busy} onClick={() => setConfirm('delete')}><Trash2 className="size-4" aria-hidden /> Delete</Button>}
        </div>
      )}

      {confirm && (
        <div role="alertdialog" aria-label={confirm === 'cancel' ? 'Confirm cancel' : 'Confirm delete'}
          className="mb-4 flex flex-wrap items-center gap-3 rounded-lg border border-border bg-card p-4 text-sm">
          <p className="flex-1">
            {confirm === 'cancel'
              ? 'Cancel this trip? It stays in your list as cancelled and you can restore it later.'
              : 'Delete this trip for everyone? Its itinerary goes with it. This can’t be undone from the app.'}
          </p>
          <Button variant="destructive" size="sm" disabled={busy} onClick={() => (confirm === 'cancel' ? run('cancel') : doDelete())}>
            {confirm === 'cancel' ? 'Yes, cancel trip' : 'Yes, delete trip'}
          </Button>
          <Button variant="ghost" size="sm" onClick={() => setConfirm(null)}>Keep trip</Button>
        </div>
      )}

      <div className="grid gap-4 lg:grid-cols-3">
        <div className="grid content-start gap-4 lg:col-span-2">
          <Overview t={t} />
          <ItineraryCard t={t} />
          <BudgetLinkCard t={t} />
          <ExpensesLinkCard t={t} />
          <ToolsCard t={t} />
          <ActivityCard t={t} />
        </div>
        <MembersPanel trip={t} />
      </div>
    </>
  )
}

function Overview({ t }: { t: TripDetail }) {
  const rows: [string, string][] = [
    ['Dates', `${formatDate(t.startDate)} – ${formatDate(t.endDate)}`],
    ['Length', `${t.durationDays} ${t.durationDays === 1 ? 'day' : 'days'}`],
    ['Travelling as', t.groupType],
    ['Budget', formatMoney(t.totalBudget, t.currency)],
  ]
  return (
    <Card>
      <CardHeader><CardTitle>Overview</CardTitle></CardHeader>
      <CardContent>
        {t.daysUntilStart !== null && (
          <p className="mb-3 flex items-center gap-2 text-sm"><CalendarDays className="size-4 text-primary" aria-hidden />
            {t.daysUntilStart === 0 ? 'Starts today' : `Starts in ${t.daysUntilStart} ${t.daysUntilStart === 1 ? 'day' : 'days'}`}</p>
        )}
        <dl className="grid gap-3 text-sm sm:grid-cols-2">
          {rows.map(([k, v]) => <div key={k}><dt className="text-muted-foreground">{k}</dt><dd className="font-medium">{v}</dd></div>)}
        </dl>
        {t.description && <p className="mt-4 whitespace-pre-line text-sm">{t.description}</p>}
      </CardContent>
    </Card>
  )
}

function ItineraryCard({ t }: { t: TripDetail }) {
  const it = t.itinerary
  return (
    <Card>
      <CardHeader><CardTitle>Itinerary</CardTitle></CardHeader>
      <CardContent>
        {it ? (
          <div className="grid gap-3 text-sm">
            <p>{it.dayCount} {it.dayCount === 1 ? 'day' : 'days'} planned · estimated {formatMoney(it.estimatedTotal, t.currency)} · version {it.version}</p>
            {it.outOfSync && (
              <p role="note" className="flex items-start gap-2">
                <AlertTriangle className="mt-0.5 size-4 shrink-0 text-[var(--status-warning)]" aria-hidden />
                <span>The trip is now {t.durationDays} days long but the itinerary covers {it.dayCount}. Regenerate it to fit.</span>
              </p>
            )}
            <div><Link to={`/trips/${t.id}/itinerary`} className={buttonVariants({ size: 'sm' })}>View itinerary</Link></div>
          </div>
        ) : (
          <div className="grid gap-3 text-sm">
            <p className="text-muted-foreground">This trip has no itinerary yet. The AI planner creates a trip together with its itinerary.</p>
            <div><Link to="/planner" className={buttonVariants({ size: 'sm', variant: 'outline' })}>Open the AI planner</Link></div>
          </div>
        )}
      </CardContent>
    </Card>
  )
}

function ActivityCard({ t }: { t: TripDetail }) {
  return (
    <Card>
      <CardHeader><CardTitle>Activity</CardTitle></CardHeader>
      <CardContent>
        <ul className="divide-y divide-border text-sm">
          {t.activity.map((a, i) => (
            <li key={`${a.type}-${a.occurredAtUtc}-${i}`} className="flex items-start justify-between gap-3 py-2">
              <span>{a.message}{a.actorName ? <span className="text-muted-foreground"> · {a.actorName}</span> : null}</span>
              <time dateTime={a.occurredAtUtc} className="shrink-0 text-xs text-muted-foreground">{timeAgo(a.occurredAtUtc)}</time>
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  )
}

function BudgetLinkCard({ t }: { t: TripDetail }) {
  return (
    <Card>
      <CardHeader><CardTitle>Budget & payments</CardTitle></CardHeader>
      <CardContent className="grid gap-3 text-sm">
        <p>Trip budget {formatMoney(t.totalBudget, t.currency)}. See how it is split, what each member owes and what has been paid.</p>
        <div><Link to={`/trips/${t.id}/budget`} className={buttonVariants({ size: 'sm', variant: 'outline' })}>Open budget & payments</Link></div>
      </CardContent>
    </Card>
  )
}

function ToolsCard({ t }: { t: TripDetail }) {
  const links: [string, string, string][] = [
    ['documents', 'Documents', 'Tickets, bookings and insurance in one place'],
    ['analytics', 'Analytics', 'Spending by category, day and person'],
    ['assistant', 'Ask AI', 'Questions about this trip'],
  ]
  return (
    <Card>
      <CardHeader><CardTitle>Trip tools</CardTitle></CardHeader>
      <CardContent className="grid gap-2 text-sm sm:grid-cols-2">
        {links.map(([path, label, hint]) => (
          <Link key={path} to={`/trips/${t.id}/${path}`} className="rounded-lg border border-border p-3 hover:bg-muted">
            <span className="font-medium">{label}</span>
            <span className="block text-xs text-muted-foreground">{hint}</span>
          </Link>
        ))}
      </CardContent>
    </Card>
  )
}

function ExpensesLinkCard({ t }: { t: TripDetail }) {
  return (
    <Card>
      <CardHeader><CardTitle>Expenses & settling up</CardTitle></CardHeader>
      <CardContent className="grid gap-3 text-sm">
        <p>Add what the group spends, split it however you like, and see who owes whom.</p>
        <div><Link to={`/trips/${t.id}/expenses`} className={buttonVariants({ size: 'sm', variant: 'outline' })}>Open expenses & settlement</Link></div>
      </CardContent>
    </Card>
  )
}
