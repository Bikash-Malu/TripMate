import { CalendarClock, CheckCircle2, Compass, Heart, Map, Plane, Users, Wallet, HandCoins, Receipt } from 'lucide-react'
import { Link } from 'react-router-dom'
import { BarChartCard } from '@/components/common/BarChartCard'
import { EmptyState } from '@/components/common/EmptyState'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { StatCard } from '@/components/common/StatCard'
import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/AuthProvider'
import { formatDate, formatMoney, timeAgo } from '@/lib/format'
import { cn } from '@/lib/utils'
import { budgetBars, expenseBars, monthlyTravelBars, paymentStatusBars } from './chartData'
import type { CurrencyAmount } from './types'
import { useDashboard } from './useDashboard'

function Amounts({ values, empty }: { values: CurrencyAmount[]; empty: string }) {
  if (values.length === 0) return <span className="text-base font-normal text-muted-foreground">{empty}</span>
  return <>{values.map((v) => <div key={v.currency}>{formatMoney(v.amount, v.currency)}</div>)}</>
}

function DashboardSkeleton() {
  return (
    <div role="status" aria-label="Loading dashboard" className="grid grid-cols-1 gap-4">
      <div className="grid grid-cols-2 gap-3 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, i) => <Skeleton key={i} className="h-28" />)}
      </div>
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <Skeleton className="h-72" /><Skeleton className="h-72" />
      </div>
    </div>
  )
}

const QUICK_ACTIONS = [
  { to: '/trips', label: 'Create New Trip', icon: Plane, primary: true },
  { to: '/planner', label: 'Generate AI Itinerary', icon: Compass },
  { to: '/trips', label: 'View My Trips', icon: Map },
  { to: '/favorites', label: 'View Favorites', icon: Heart },
] as const

export function DashboardPage() {
  const { user } = useAuth()
  const { summary, statistics, activity, isLoading, isError, refetch } = useDashboard()

  const actions = (
    <div className="grid w-full grid-cols-2 gap-2 sm:flex sm:w-auto sm:flex-wrap">
      {QUICK_ACTIONS.map(({ to, label, icon: Icon, ...rest }) => (
        <Link key={label} to={to} className={cn(buttonVariants({ variant: 'primary' in rest ? 'default' : 'outline', size: 'sm' }), 'h-auto min-h-8 justify-start px-2.5 py-1.5 text-left sm:justify-center sm:px-3')}>
          <Icon className="size-4" aria-hidden /> {label}
        </Link>
      ))}
    </div>
  )

  return (
    <>
      <PageHeader title="Dashboard" description={user ? `Welcome back, ${user.firstName}.` : undefined} actions={actions} />

      {isLoading && <DashboardSkeleton />}
      {!isLoading && isError && <ErrorState message="We could not load your dashboard." onRetry={refetch} />}

      {summary.data && statistics.data && activity.data && (() => {
        const s = summary.data
        const stats = statistics.data
        const budget = budgetBars(stats.budgetDistribution)
        const expenses = expenseBars(stats.expenseCategories)
        const note = (omitted: number) => omitted > 0 ? `${omitted} item${omitted > 1 ? 's' : ''} in other currencies not shown.` : undefined

        return (
          <div className="grid min-w-0 grid-cols-1 gap-6">
            {s.totalTrips === 0 && (
              <EmptyState
                icon={Plane}
                title="No trips yet"
                description="Create a trip or let AI draft an itinerary. Your stats and charts will appear here."
                action={<Link to="/planner" className={buttonVariants({ size: 'sm' })}>Plan with AI</Link>}
              />
            )}

            <section aria-label="Key figures" className="grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
              <StatCard label="Total trips" icon={Map}>{s.totalTrips}</StatCard>
              <StatCard label="Upcoming" icon={CalendarClock}>{s.upcomingTrips}</StatCard>
              <StatCard label="Completed" icon={CheckCircle2}>{s.completedTrips}</StatCard>
              <StatCard label="Travelers" icon={Users} hint="Distinct people across your trips">{s.totalTravelers}</StatCard>
              <StatCard label="Planned budget" icon={Wallet}><Amounts values={s.totalPlannedBudget} empty="—" /></StatCard>
              <StatCard label="Actual expenses" icon={Receipt}><Amounts values={s.totalActualExpenses} empty="None recorded" /></StatCard>
              <StatCard label="Pending contributions" icon={HandCoins}><Amounts values={s.pendingContributions} empty="None pending" /></StatCard>
            </section>

            <section aria-label="Charts" className="grid grid-cols-1 gap-4 lg:grid-cols-2">
              <BarChartCard title="Monthly travel" description="Trips by start month" data={monthlyTravelBars(stats.monthlyTravel)}
                emptyMessage="No trips scheduled in this period." />
              <BarChartCard title="Budget distribution" orientation="row"
                description={[budget.currency && `Largest trip budgets (${budget.currency})`, note(budget.omitted)].filter(Boolean).join(' · ') || 'Largest trip budgets'}
                data={budget.data} formatValue={(v) => formatMoney(v, budget.currency ?? 'INR', true)}
                emptyMessage="Set a budget on a trip to see how it compares." />
              <BarChartCard title="Expense categories" orientation="row"
                description={[expenses.currency && `Spending by category (${expenses.currency})`, note(expenses.omitted)].filter(Boolean).join(' · ') || 'Spending by category'}
                data={expenses.data} formatValue={(v) => formatMoney(v, expenses.currency ?? 'INR', true)}
                emptyMessage="No expenses recorded yet." />
              <BarChartCard title="Payment status" orientation="row" description="Member contributions by status"
                data={paymentStatusBars(stats.paymentStatus)} emptyMessage="No contributions tracked yet." />
            </section>

            <section aria-label="Details" className="grid grid-cols-1 gap-4 lg:grid-cols-3">
              <Card>
                <CardHeader><CardTitle>Upcoming travel dates</CardTitle></CardHeader>
                <CardContent>
                  {s.upcomingTravelDates.length === 0 ? <p className="text-sm text-muted-foreground">Nothing scheduled.</p> : (
                    <ul className="divide-y divide-border">
                      {s.upcomingTravelDates.map((t) => (
                        <li key={t.id} className="flex items-center justify-between gap-3 py-2 text-sm">
                          <div className="min-w-0">
                            <div className="truncate font-medium"><Link to={`/trips/${t.id}`} className="hover:underline">{t.name}</Link></div>
                            <div className="truncate text-muted-foreground">{t.destination} · {formatDate(t.startDate)}</div>
                          </div>
                          <span className="shrink-0 text-muted-foreground">{t.daysUntilStart === 0 ? 'Today' : `in ${t.daysUntilStart}d`}</span>
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>
              <Card>
                <CardHeader><CardTitle>Recent activity</CardTitle></CardHeader>
                <CardContent>
                  {activity.data.length === 0 ? <p className="text-sm text-muted-foreground">No activity yet.</p> : (
                    <ul className="divide-y divide-border">
                      {activity.data.map((a, i) => (
                        <li key={`${a.occurredAtUtc}-${i}`} className="flex items-center justify-between gap-3 py-2 text-sm">
                          <span className="min-w-0 truncate">{a.tripId ? <Link to={`/trips/${a.tripId}`} className="hover:underline">{a.message}</Link> : a.message}</span>
                          <time dateTime={a.occurredAtUtc} className="shrink-0 text-muted-foreground">{timeAgo(a.occurredAtUtc)}</time>
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>
              <Card>
                <CardHeader><CardTitle>Favorite destinations</CardTitle></CardHeader>
                <CardContent>
                  {s.favoriteDestinations.length === 0 ? <p className="text-sm text-muted-foreground">No favorites saved yet.</p> : (
                    <ul className="flex flex-wrap gap-2">
                      {s.favoriteDestinations.map((f) => <li key={f.id} className={cn('rounded-full bg-muted px-3 py-1 text-sm')}>{f.name}</li>)}
                    </ul>
                  )}
                </CardContent>
              </Card>
            </section>
          </div>
        )
      })()}
    </>
  )
}
