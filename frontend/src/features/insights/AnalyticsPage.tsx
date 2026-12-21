import { Banknote, CalendarDays, Receipt, Scale, Users, Wallet } from 'lucide-react'
import { Link, useParams } from 'react-router-dom'
import { BarChartCard } from '@/components/common/BarChartCard'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { StatCard } from '@/components/common/StatCard'
import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { formatDate, formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { useTrip } from '@/features/trips/useTrips'
import type { TripAnalytics } from './types'
import { useTripAnalytics } from './useInsights'

/** How a trip's money is going: spending by category, day and person, against the budget. */
export function AnalyticsPage() {
  const { tripId = '' } = useParams()
  const trip = useTrip(tripId)
  const a = useTripAnalytics(tripId)
  const back = <Link to={`/trips/${tripId}`} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>← Back to trip</Link>

  if (a.isError) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(a.error).code)
    return (
      <div className="grid gap-4">
        <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load the analytics.'} {...(gone ? {} : { onRetry: () => void a.refetch() })} />
        <Link to="/trips" className={buttonVariants({ variant: 'outline' })}>Back to my trips</Link>
      </div>
    )
  }
  return (
    <>
      <PageHeader title="Trip analytics" description={trip.data?.name ?? ' '} actions={back} />
      {!a.data ? <div role="status" aria-label="Loading analytics" className="grid gap-4"><Skeleton className="h-24" /><Skeleton className="h-64" /></div> : <Body d={a.data} />}
    </>
  )
}

const plural = (n: number, one: string, many = `${one}s`) => `${n} ${n === 1 ? one : many}`

function Body({ d }: { d: TripAnalytics }) {
  const money = (n: number) => formatMoney(n, d.currency)
  const over = d.remaining < 0
  const pct = d.budget > 0 ? Math.round((d.spent / d.budget) * 100) : null
  return (
    <div className="grid gap-6">
      <section aria-label="Key figures" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        <StatCard label="Budget" icon={Wallet}>{money(d.budget)}</StatCard>
        <StatCard label="Spent" icon={Receipt} hint={pct === null ? plural(d.expenseCount, 'expense') : `${pct}% of budget · ${plural(d.expenseCount, 'expense')}`}>{money(d.spent)}</StatCard>
        <StatCard label={over ? 'Over budget by' : 'Left to spend'} icon={Scale}>
          <span className={over ? 'text-destructive' : undefined}>{money(Math.abs(d.remaining))}</span></StatCard>
        <StatCard label="Average per day" icon={CalendarDays} hint={`Over ${plural(d.dayCount, 'day')}`}>{money(d.averagePerDay)}</StatCard>
        <StatCard label="Average per person" icon={Users} hint={plural(d.memberCount, 'member')}>{money(d.averagePerPerson)}</StatCard>
        <StatCard label="Itinerary estimate" icon={Banknote} hint="What the plan's stops add up to">{money(d.itineraryEstimate)}</StatCard>
      </section>

      <section aria-label="Charts" className="grid gap-4 lg:grid-cols-2">
        <BarChartCard title="Spending by category" orientation="row" description={`Amounts in ${d.currency}`}
          data={d.byCategory.map((c) => ({ label: c.category, value: c.spent }))} formatValue={(v) => formatMoney(v, d.currency, true)}
          emptyMessage="No expenses yet." />
        <BarChartCard title="Spending by day" description={`Amounts in ${d.currency}`}
          data={d.byDate.map((p) => ({ label: formatDate(p.date).replace(/ \d{4}$/, ''), value: p.amount }))} formatValue={(v) => formatMoney(v, d.currency, true)}
          emptyMessage="No expenses yet." />
      </section>

      <section className="grid gap-4 lg:grid-cols-2">
        <Card>
          <CardHeader><CardTitle>Budget by category</CardTitle></CardHeader>
          <CardContent className="text-sm">
            {d.byCategory.length === 0 ? <p className="text-muted-foreground">Nothing spent or budgeted yet.</p> : (
              <table className="w-full">
                <thead><tr className="text-left text-xs text-muted-foreground"><th className="pb-2 font-medium">Category</th><th className="pb-2 text-right font-medium">Spent</th><th className="pb-2 text-right font-medium">Budgeted</th></tr></thead>
                <tbody>
                  {d.byCategory.map((c) => {
                    const exceeded = c.allocated > 0 && c.spent > c.allocated
                    return (
                      <tr key={c.category} className="border-t border-border">
                        <td className="py-1.5">{c.category}</td>
                        <td className={`py-1.5 text-right ${exceeded ? 'font-medium text-destructive' : ''}`}>{money(c.spent)}{exceeded ? ' (over)' : ''}</td>
                        <td className="py-1.5 text-right">{c.allocated > 0 ? money(c.allocated) : '—'}</td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader><CardTitle>Who paid and whose share</CardTitle></CardHeader>
          <CardContent className="text-sm">
            {d.byPerson.length === 0 ? <p className="text-muted-foreground">No members yet.</p> : (
              <table className="w-full">
                <thead><tr className="text-left text-xs text-muted-foreground"><th className="pb-2 font-medium">Person</th><th className="pb-2 text-right font-medium">Paid</th><th className="pb-2 text-right font-medium">Share</th></tr></thead>
                <tbody>
                  {d.byPerson.map((p) => (
                    <tr key={p.userId} className="border-t border-border">
                      <td className="py-1.5">{p.name}{!p.isMember && <span className="text-xs text-muted-foreground"> (left the trip)</span>}</td>
                      <td className="py-1.5 text-right">{money(p.paid)}</td>
                      <td className="py-1.5 text-right">{money(p.share)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </CardContent>
        </Card>
      </section>

      <Card>
        <CardHeader><CardTitle>Contributions</CardTitle></CardHeader>
        <CardContent className="grid gap-2 text-sm">
          {d.contributions.peopleCount === 0 ? <p className="text-muted-foreground">No contribution targets have been set.</p> : (
            <>
              <p>{money(d.contributions.paid)} paid of {money(d.contributions.target)} · {money(d.contributions.outstanding)} still to come.</p>
              <p className="text-muted-foreground">{d.contributions.paidInFullCount} of {d.contributions.peopleCount} {d.contributions.peopleCount === 1 ? 'person has' : 'people have'} paid in full.</p>
              <progress className="h-2 w-full" max={d.contributions.target || 1} value={Math.min(d.contributions.paid, d.contributions.target)} aria-label="Contributions paid" />
            </>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
