import { CalendarDays, ChevronLeft, ChevronRight, Compass, Map, Plus, Search, Users } from 'lucide-react'
import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { EmptyState } from '@/components/common/EmptyState'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { SelectField } from '@/components/forms/SelectField'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { formatDate, formatMoney } from '@/lib/format'
import { useDebouncedCallback } from '@/lib/useDebouncedCallback'
import { StatusBadge } from './StatusBadge'
import { SORTS, STATUS_FILTERS, type TripListParams, type TripSummary } from './types'
import { useTripsList } from './useTrips'

const DEFAULT_SORT = 'start_desc'

export function TripsPage() {
  const [params, setParams] = useSearchParams()
  const query: TripListParams = {
    search: params.get('q') ?? '',
    status: params.get('status') ?? '',
    sort: params.get('sort') ?? DEFAULT_SORT,
    page: Math.max(1, Number(params.get('page')) || 1),
  }
  const [searchText, setSearchText] = useState(query.search)
  const trips = useTripsList(query)

  /** Filters live in the URL so a filtered list can be bookmarked and Back works. Changing a filter returns to page 1. */
  const update = (changes: Partial<Record<'q' | 'status' | 'sort' | 'page', string>>) =>
    setParams((prev) => {
      const next = new URLSearchParams(prev)
      for (const [k, v] of Object.entries(changes)) {
        if (!v || (k === 'sort' && v === DEFAULT_SORT) || (k === 'page' && v === '1')) next.delete(k)
        else next.set(k, v)
      }
      if (!('page' in changes)) next.delete('page')
      return next
    }, { replace: true })
  const applySearch = useDebouncedCallback((q: string) => update({ q: q.trim() }), 300)

  const filtered = !!(query.search || query.status)
  const data = trips.data

  return (
    <>
      <PageHeader
        title="My Trips"
        description="Everything you're planning, taking or have taken."
        actions={
          <div className="flex gap-2">
            <Link to="/planner" className={buttonVariants({ variant: 'outline' })}><Compass className="size-4" aria-hidden /> Plan with AI</Link>
            <Link to="/trips/new" className={buttonVariants()}><Plus className="size-4" aria-hidden /> New trip</Link>
          </div>
        }
      />

      <form role="search" aria-label="Filter trips" onSubmit={(e) => e.preventDefault()} className="mb-6 grid gap-3 sm:grid-cols-[1fr_12rem_14rem]">
        <div className="flex flex-col gap-1.5">
          <label htmlFor="trip-search" className="text-sm font-medium">Search</label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden />
            <Input
              id="trip-search" type="search" className="pl-9" placeholder="Trip name or destination" maxLength={100}
              value={searchText} onChange={(e) => { setSearchText(e.target.value); applySearch(e.target.value) }}
            />
          </div>
        </div>
        <SelectField label="Status" value={query.status} onChange={(e) => update({ status: e.target.value })}>
          <option value="">Active trips</option>
          {STATUS_FILTERS.map((s) => <option key={s} value={s}>{s}</option>)}
        </SelectField>
        <SelectField label="Sort by" value={query.sort} onChange={(e) => update({ sort: e.target.value })}>
          {SORTS.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
        </SelectField>
      </form>

      {trips.isLoading && (
        <div role="status" aria-label="Loading trips" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {Array.from({ length: 6 }, (_, i) => <Skeleton key={i} className="h-44" />)}
        </div>
      )}
      {trips.isError && !data && <ErrorState message="We could not load your trips." onRetry={() => void trips.refetch()} />}

      {data && data.items.length === 0 && (filtered
        ? <EmptyState icon={Search} title="No trips match" description="Try a different search or status."
            action={<Button variant="outline" onClick={() => { setSearchText(''); setParams({}, { replace: true }) }}>Clear filters</Button>} />
        : <EmptyState icon={Map} title="No trips yet" description="Plan one with AI or add one yourself."
            action={<Link to="/planner" className={buttonVariants({ size: 'sm' })}>Plan with AI</Link>} />)}

      {data && data.items.length > 0 && (
        <>
          <p className="sr-only" role="status">{data.totalCount} {data.totalCount === 1 ? 'trip' : 'trips'} found</p>
          <ul className={`grid gap-4 sm:grid-cols-2 xl:grid-cols-3 ${trips.isFetching ? 'opacity-70' : ''}`}>
            {data.items.map((t) => <li key={t.id}><TripCard trip={t} /></li>)}
          </ul>
          {data.totalPages > 1 && (
            <nav aria-label="Pagination" className="mt-6 flex items-center justify-between">
              <Button variant="outline" size="sm" disabled={data.page <= 1} onClick={() => update({ page: String(data.page - 1) })}>
                <ChevronLeft className="size-4" aria-hidden /> Previous
              </Button>
              <span className="text-sm text-muted-foreground">Page {data.page} of {data.totalPages}</span>
              <Button variant="outline" size="sm" disabled={data.page >= data.totalPages} onClick={() => update({ page: String(data.page + 1) })}>
                Next <ChevronRight className="size-4" aria-hidden />
              </Button>
            </nav>
          )}
        </>
      )}
    </>
  )
}

function TripCard({ trip: t }: { trip: TripSummary }) {
  return (
    <Card className="relative h-full transition-shadow focus-within:outline-2 focus-within:outline-ring hover:shadow-md">
      <div className="flex h-full flex-col gap-3 p-5">
        <div className="flex items-start justify-between gap-2">
          <h2 className="min-w-0 text-base font-semibold">
            <Link to={`/trips/${t.id}`} className="after:absolute after:inset-0 hover:underline focus-visible:outline-none">{t.name}</Link>
          </h2>
          <StatusBadge status={t.status} className="shrink-0" />
        </div>
        <p className="text-sm text-muted-foreground">{t.destination}</p>
        <dl className="mt-auto grid gap-1 text-sm">
          <div className="flex items-center gap-2"><CalendarDays className="size-4 text-muted-foreground" aria-hidden />
            <dt className="sr-only">Dates</dt><dd>{formatDate(t.startDate)} – {formatDate(t.endDate)}</dd></div>
          <div className="flex items-center gap-2"><Users className="size-4 text-muted-foreground" aria-hidden />
            <dt className="sr-only">Members</dt><dd>{t.memberCount} {t.memberCount === 1 ? 'member' : 'members'}{t.yourRole === 'NormalUser' ? ' · You’re a member' : ''}</dd></div>
          <div className="flex justify-between pt-1">
            <dt className="text-muted-foreground">Budget</dt><dd className="font-medium tabular-nums">{formatMoney(t.totalBudget, t.currency)}</dd>
          </div>
        </dl>
      </div>
    </Card>
  )
}
