import { Link, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/AuthProvider'
import { toApiError } from '@/services/apiClient'
import { useTrip } from '@/features/trips/useTrips'
import { ExpensesCard } from './ExpensesCard'
import { SettlementCard } from './SettlementCard'
import { useExpenses, useSettlement } from './useExpenses'

/** Shared expenses for one trip and who owes whom. */
export function ExpensesPage() {
  const { tripId = '' } = useParams()
  const { user } = useAuth()
  const trip = useTrip(tripId)
  const expenses = useExpenses(tripId)
  const settlement = useSettlement(tripId)
  const back = <Link to={`/trips/${tripId}`} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>← Back to trip</Link>

  const failed = expenses.isError ? expenses : settlement.isError ? settlement : null
  if (failed) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(failed.error).code)
    return (
      <div className="grid gap-4">
        <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load the expenses.'}
          {...(gone ? {} : { onRetry: () => { void expenses.refetch(); void settlement.refetch() } })} />
        <Link to="/trips" className={buttonVariants({ variant: 'outline' })}>Back to my trips</Link>
      </div>
    )
  }
  const ready = expenses.data && settlement.data && trip.data && user
  return (
    <>
      <PageHeader title="Expenses & settlement" description={trip.data?.name ?? ' '} actions={back} />
      {!ready
        ? <div role="status" aria-label="Loading expenses" className="grid gap-4"><Skeleton className="h-48" /><Skeleton className="h-64" /></div>
        : (
          <div className="grid gap-4 lg:grid-cols-2">
            <ExpensesCard tripId={tripId} data={expenses.data!} members={trip.data!.members} meId={user.id} />
            <SettlementCard tripId={tripId} data={settlement.data!} meId={user.id} isManager={trip.data!.yourRole === 'TripManager'} />
          </div>
        )}
    </>
  )
}
