import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Loader2, Sparkles } from 'lucide-react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { FormField } from '@/components/forms/FormField'
import { SelectField } from '@/components/forms/SelectField'
import { TextareaField } from '@/components/forms/TextareaField'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/AuthProvider'
import { DestinationField } from '@/features/places/DestinationField'
import { toApiError } from '@/services/apiClient'
import { plannerApi } from './plannerApi'
import { MAX_DAYS, plannerSchema, todayIso, type PlannerValues } from './schemas'
import { plannerKeys, usePlannerOptions } from './useItinerary'

const label = (v: string) => v.replace(/([a-z])([A-Z])/g, '$1-$2').replace('Mid-Range', 'Mid-range')

export function PlannerPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const qc = useQueryClient()
  const [searchParams] = useSearchParams()
  const options = usePlannerOptions()

  const { register, handleSubmit, control, setError, formState: { errors } } = useForm<PlannerValues>({
    resolver: zodResolver(plannerSchema),
    defaultValues: {
      destination: searchParams.get('destination') ?? '', startDate: '', endDate: '', currency: user?.preferredCurrency ?? 'INR', groupType: 'Friends',
      travelers: 2, interests: [], pace: 'Moderate', accommodation: 'MidRange', notes: '',
    },
  })

  const generate = useMutation({
    mutationFn: (v: PlannerValues) => plannerApi.generate({
      destination: v.destination.trim(), startDate: v.startDate, endDate: v.endDate, budget: v.budget,
      currency: v.currency.toUpperCase(), groupType: v.groupType, travelers: v.travelers, interests: v.interests,
      pace: v.pace, accommodation: v.accommodation, notes: v.notes.trim() || null,
    }),
    onSuccess: (itinerary) => {
      qc.setQueryData(plannerKeys.itinerary(itinerary.tripId), itinerary)
      void qc.invalidateQueries({ queryKey: ['dashboard'] })
      void navigate(`/trips/${itinerary.tripId}/itinerary`)
    },
    onError: (err) => {
      // Surface server-side field errors next to the fields they belong to.
      const { details } = toApiError(err)
      for (const [key, messages] of Object.entries(details ?? {})) {
        const field = (key.charAt(0).toLowerCase() + key.slice(1)) as keyof PlannerValues
        if (field in plannerSchema.shape && messages[0]) setError(field, { message: messages[0] })
      }
    },
  })

  const startDate = useWatch({ control, name: 'startDate' })
  const notesLength = useWatch({ control, name: 'notes' })?.length ?? 0
  const pending = generate.isPending
  const error = generate.error ? toApiError(generate.error) : null

  if (options.isLoading)
    return <div role="status" aria-label="Loading planner" className="grid gap-4"><Skeleton className="h-10 w-64" /><Skeleton className="h-96" /></div>
  if (options.isError || !options.data)
    return <ErrorState message="We could not load the planner." onRetry={() => void options.refetch()} />
  const opts = options.data

  return (
    <>
      <PageHeader title="AI Trip Planner" description="Tell us what you like and we'll draft a day-by-day plan." />

      {error && !pending && (
        <p role="alert" className="mb-4 rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{error.message}</p>
      )}

      <Card className="relative">
        {pending && (
          <div role="status" className="absolute inset-0 z-10 flex flex-col items-center justify-center gap-3 rounded-[inherit] bg-background/80 p-6 text-center backdrop-blur-sm">
            <Loader2 className="size-10 animate-spin text-primary" aria-hidden />
            <p className="text-sm font-medium">Planning your trip. This usually takes a few seconds…</p>
          </div>
        )}
        <CardContent className="pt-5">
          <form onSubmit={handleSubmit((v) => generate.mutate(v))} noValidate aria-label="Trip preferences">
            <fieldset disabled={pending} className="grid gap-5 sm:grid-cols-2">
              <div className="sm:col-span-2">
                <Controller control={control} name="destination" render={({ field }) => (
                  <DestinationField label="Destination" placeholder="e.g. Jaipur, India" value={field.value} onChange={field.onChange} onBlur={field.onBlur} error={errors.destination?.message} />
                )} />
              </div>
              <FormField label="Start date" type="date" min={todayIso()} error={errors.startDate?.message} {...register('startDate')} />
              <FormField label="End date" type="date" min={startDate || todayIso()} error={errors.endDate?.message} {...register('endDate')} />
              <FormField label="Total budget" type="number" inputMode="decimal" min="0" step="any" error={errors.budget?.message} {...register('budget', { valueAsNumber: true })} />
              <FormField label="Currency" maxLength={3} autoComplete="off" error={errors.currency?.message} {...register('currency')} />
              <SelectField label="Travelling as" error={errors.groupType?.message} {...register('groupType')}>
                {opts.groupTypes.map((g) => <option key={g} value={g}>{label(g)}</option>)}
              </SelectField>
              <FormField label="Number of travellers" type="number" min={1} max={opts.maxTravelers} error={errors.travelers?.message} {...register('travelers', { valueAsNumber: true })} />
              <SelectField label="Pace" error={errors.pace?.message} {...register('pace')}>
                {opts.paces.map((p) => <option key={p} value={p}>{label(p)}</option>)}
              </SelectField>
              <SelectField label="Accommodation" error={errors.accommodation?.message} {...register('accommodation')}>
                {opts.accommodationLevels.map((a) => <option key={a} value={a}>{label(a)}</option>)}
              </SelectField>

              <fieldset className="sm:col-span-2">
                <legend className="mb-2 text-sm font-medium">Interests <span className="font-normal text-muted-foreground">(choose up to 8)</span></legend>
                <div className="flex flex-wrap gap-2">
                  {opts.interests.map((i) => (
                    <label
                      key={i}
                      className="cursor-pointer rounded-full border border-border bg-card px-3 py-1.5 text-sm transition-colors has-[:checked]:border-primary has-[:checked]:bg-primary has-[:checked]:text-primary-foreground has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-ring"
                    >
                      <input type="checkbox" value={i} className="sr-only" {...register('interests')} />
                      {i}
                    </label>
                  ))}
                </div>
                {errors.interests?.message && <p role="alert" className="mt-1.5 text-sm text-destructive">{errors.interests.message}</p>}
              </fieldset>

              <div className="sm:col-span-2">
                <TextareaField
                  label="Anything else? (optional)" placeholder="Dietary needs, mobility, must-see places…" maxLength={500}
                  hint={`${notesLength}/500`} error={errors.notes?.message} {...register('notes')}
                />
              </div>

              <div className="flex items-center gap-3 sm:col-span-2">
                <Button type="submit" disabled={pending}>
                  <Sparkles className="size-4" aria-hidden /> {pending ? 'Planning…' : 'Generate itinerary'}
                </Button>
                <span className="text-xs text-muted-foreground">Up to {MAX_DAYS} days. Costs are estimates.</span>
              </div>
            </fieldset>
          </form>
        </CardContent>
      </Card>
    </>
  )
}
