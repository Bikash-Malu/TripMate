import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { FormField } from '@/components/forms/FormField'
import { SelectField } from '@/components/forms/SelectField'
import { TextareaField } from '@/components/forms/TextareaField'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/AuthProvider'
import { applyServerFieldErrors } from '@/lib/formErrors'
import { toApiError } from '@/services/apiClient'
import { tripSchema, type TripValues } from './schemas'
import { GROUP_TYPES, type TripDetail, type TripRequest } from './types'
import { useTrip, useTripMutations } from './useTrips'

const FIELDS = ['name', 'destination', 'startDate', 'endDate', 'budget', 'currency', 'groupType', 'description']

/** Create (/trips/new) and edit (/trips/:id/edit) share one form. */
export function TripFormPage() {
  const { tripId } = useParams()
  const editing = !!tripId
  const trip = useTrip(tripId ?? '', editing)

  if (!editing) return <TripFormView />
  if (trip.isLoading) return <div role="status" aria-label="Loading trip" className="grid gap-4"><Skeleton className="h-10 w-64" /><Skeleton className="h-96" /></div>
  if (trip.isError || !trip.data) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(trip.error).code)
    return <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load this trip.'}
      {...(gone ? {} : { onRetry: () => void trip.refetch() })} />
  }
  if (!trip.data.availableActions.includes('edit'))
    return (
      <div className="grid gap-4">
        <ErrorState message={trip.data.yourRole === 'TripManager' ? 'Restore this trip before editing it.' : 'Only a trip manager can edit this trip.'} />
        <Link to={`/trips/${trip.data.id}`} className={buttonVariants({ variant: 'outline' })}>Back to trip</Link>
      </div>
    )
  return <TripFormView trip={trip.data} />
}

function TripFormView({ trip }: { trip?: TripDetail }) {
  const { user } = useAuth()
  const navigate = useNavigate()
  const toast = useToast()
  const { create, update } = useTripMutations(trip?.id)
  const mutation = trip ? update : create

  const { register, handleSubmit, setError, formState: { errors } } = useForm<TripValues>({
    resolver: zodResolver(tripSchema),
    defaultValues: trip
      ? { name: trip.name, destination: trip.destination, startDate: trip.startDate, endDate: trip.endDate, budget: trip.totalBudget,
          currency: trip.currency, groupType: trip.groupType, description: trip.description ?? '' }
      : { name: '', destination: '', startDate: '', endDate: '', currency: user?.preferredCurrency ?? 'INR', groupType: 'Friends', description: '' },
  })

  const submit = handleSubmit((v) => {
    const body: TripRequest = {
      name: v.name.trim(), destination: v.destination.trim(), startDate: v.startDate, endDate: v.endDate, groupType: v.groupType,
      budget: v.budget, currency: v.currency.toUpperCase(), description: v.description.trim() || null,
    }
    mutation.mutate(body, {
      onSuccess: (saved) => { toast.success(trip ? 'Trip updated.' : 'Trip created.'); void navigate(`/trips/${saved.id}`) },
      onError: (err) => { applyServerFieldErrors(err, setError, FIELDS) },
    })
  })

  const error = mutation.error ? toApiError(mutation.error) : null
  // A field-level error is already shown next to its field; only show the banner for the rest.
  const banner = error && !(error.details && Object.keys(error.details).length) ? error.message : null

  return (
    <>
      <PageHeader title={trip ? 'Edit trip' : 'New trip'} description={trip ? trip.name : 'Add the basics now; you can change them any time.'} />
      {banner && <p role="alert" className="mb-4 rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{banner}</p>}
      <Card>
        <CardContent className="pt-5">
          <form onSubmit={submit} noValidate aria-label={trip ? 'Edit trip' : 'New trip'}>
            <fieldset disabled={mutation.isPending} className="grid gap-5 sm:grid-cols-2">
              <FormField label="Trip name" placeholder="e.g. Goa with the gang" error={errors.name?.message} {...register('name')} />
              <FormField label="Destination" placeholder="e.g. Goa, India" error={errors.destination?.message} {...register('destination')} />
              <FormField label="Start date" type="date" error={errors.startDate?.message} {...register('startDate')} />
              <FormField label="End date" type="date" error={errors.endDate?.message} {...register('endDate')} />
              <FormField label="Total budget" type="number" inputMode="decimal" min="0" step="any" error={errors.budget?.message} {...register('budget', { valueAsNumber: true })} />
              <FormField label="Currency" maxLength={3} autoComplete="off" error={errors.currency?.message} {...register('currency')} />
              <SelectField label="Travelling as" error={errors.groupType?.message} {...register('groupType')}>
                {GROUP_TYPES.map((g) => <option key={g} value={g}>{g}</option>)}
              </SelectField>
              <div className="sm:col-span-2">
                <TextareaField label="Description (optional)" maxLength={2000} error={errors.description?.message} {...register('description')} />
              </div>
              {trip?.itinerary && (
                <p className="text-sm text-muted-foreground sm:col-span-2">
                  This trip has an itinerary. Moving the dates moves its days too; if you change the trip’s length you’ll be asked to regenerate it.
                </p>
              )}
              <div className="flex gap-2 sm:col-span-2">
                <Button type="submit" disabled={mutation.isPending}>{mutation.isPending ? 'Saving…' : trip ? 'Save changes' : 'Create trip'}</Button>
                <Link to={trip ? `/trips/${trip.id}` : '/trips'} className={buttonVariants({ variant: 'ghost' })}>Cancel</Link>
              </div>
            </fieldset>
          </form>
        </CardContent>
      </Card>
    </>
  )
}
