import { Link, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { toApiError } from '@/services/apiClient'
import { useTrip } from '@/features/trips/useTrips'
import { BudgetCard } from './BudgetCard'
import { ContributionsCard } from './ContributionsCard'
import { useBudget, useContributions } from './useFinance'

/** Budget breakdown and member contributions for one trip. */
export function BudgetPage() {
  const { tripId = '' } = useParams()
  const trip = useTrip(tripId)
  const budget = useBudget(tripId)
  const contributions = useContributions(tripId)
  const back = <Link to={`/trips/${tripId}`} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>← Back to trip</Link>

  const failed = budget.isError ? budget : contributions.isError ? contributions : null
  if (failed) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(failed.error).code)
    return (
      <div className="grid gap-4">
        <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load the budget.'}
          {...(gone ? {} : { onRetry: () => { void budget.refetch(); void contributions.refetch() } })} />
        <Link to="/trips" className={buttonVariants({ variant: 'outline' })}>Back to my trips</Link>
      </div>
    )
  }
  return (
    <>
      <PageHeader title="Budget & payments" description={trip.data?.name ?? ' '} actions={back} />
      {!budget.data || !contributions.data
        ? <div role="status" aria-label="Loading budget" className="grid gap-4"><Skeleton className="h-48" /><Skeleton className="h-64" /></div>
        : (
          <div className="grid gap-4 lg:grid-cols-2">
            <BudgetCard tripId={tripId} budget={budget.data} />
            <ContributionsCard tripId={tripId} data={contributions.data} />
          </div>
        )}
    </>
  )
}
