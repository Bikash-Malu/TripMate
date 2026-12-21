import { Heart, MapPin, Plane, Plus, Sparkles, Star, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { EmptyState } from '@/components/common/EmptyState'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { FormField } from '@/components/forms/FormField'
import { SelectField } from '@/components/forms/SelectField'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToast } from '@/components/ui/toast'
import { formatDate } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { StatusBadge } from '@/features/trips/StatusBadge'
import { useFavoriteMutations, useFavorites, useMyTrips } from './useFavorites'

export function FavoritesPage() {
  const toast = useToast()
  const query = useFavorites()
  const { addDestination, addTrip, remove } = useFavoriteMutations()
  const myTrips = useMyTrips()
  const [tripId, setTripId] = useState('')
  const [name, setName] = useState('')
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const fail = (e: unknown) => toast.error(toApiError(e).message)

  if (query.isLoading) return <div role="status" aria-label="Loading favorites" className="grid gap-4"><Skeleton className="h-10 w-64" /><Skeleton className="h-40" /></div>
  if (query.isError || !query.data) return <ErrorState message="We could not load your favorites." onRetry={() => void query.refetch()} />

  const f = query.data
  const submit = () => {
    if (!name.trim()) { setError('Enter a destination'); return }
    setError(null)
    addDestination.mutate({ name: name.trim(), note: note.trim() || null }, {
      onSuccess: () => { toast.success('Destination saved.'); setName(''); setNote('') }, onError: fail,
    })
  }
  const addChosenTrip = () => {
    if (!tripId) return
    addTrip.mutate(tripId, { onSuccess: () => { toast.success('Trip added to favorites.'); setTripId('') }, onError: fail })
  }
  // Only trips that are not favorites yet can be picked.
  const favoriteIds = new Set(f.trips.map((t) => t.tripId))
  const choices = (myTrips.data ?? []).filter((t) => !favoriteIds.has(t.id))
  const unsave = (id: string, what: string) => remove.mutate(id, { onSuccess: () => toast.success(`${what} removed from favorites.`), onError: fail })

  return (
    <>
      <PageHeader title="Favorites" description="Destinations you want to visit and trips you keep close." />
      <div className="grid items-start gap-5 lg:grid-cols-2">
        <Card>
          <CardHeader className="flex-row items-center justify-between">
            <CardTitle className="flex items-center gap-2"><Heart className="size-4 text-primary" aria-hidden /> Favorite destinations</CardTitle>
            <Count n={f.destinations.length} />
          </CardHeader>
          <CardContent className="grid gap-5">
            <form className="grid gap-3 rounded-lg bg-muted/60 p-4" aria-label="Save a destination" noValidate onSubmit={(e) => { e.preventDefault(); submit() }}>
              <FormField label="Destination" placeholder="e.g. Kyoto, Japan" value={name} error={error ?? undefined} onChange={(e) => setName(e.target.value)} />
              <FormField label="Note (optional)" placeholder="Why this one?" value={note} maxLength={300} onChange={(e) => setNote(e.target.value)} />
              <div><Button type="submit" disabled={addDestination.isPending}><Heart className="size-4" aria-hidden /> Save destination</Button></div>
            </form>
            {f.destinations.length === 0
              ? <EmptyState icon={Heart} title="No saved destinations" description="Save places you would like to visit and plan them with AI later." />
              : (
                <ul className="grid gap-2.5 text-sm" aria-label="Saved destinations">
                  {f.destinations.map((d) => (
                    <li key={d.id} className="flex flex-wrap items-center gap-3 rounded-lg border border-border bg-card p-3 transition-shadow hover:shadow-md">
                      <span className="grid size-10 shrink-0 place-items-center rounded-lg bg-primary/10 text-primary"><MapPin className="size-5" aria-hidden /></span>
                      <span className="grid min-w-0 flex-1">
                        <span className="truncate font-medium">{d.name}</span>
                        {d.note && <span className="truncate text-muted-foreground">{d.note}</span>}
                      </span>
                      <span className="flex gap-1">
                        <Link to={`/planner?destination=${encodeURIComponent(d.name)}`} aria-label={`Plan ${d.name} with AI`} className={buttonVariants({ size: 'sm', variant: 'outline' })}>
                          <Sparkles className="size-3.5" aria-hidden /> Plan with AI</Link>
                        <Button size="sm" variant="ghost" aria-label={`Remove ${d.name}`} disabled={remove.isPending} onClick={() => unsave(d.id, d.name)}>
                          <Trash2 className="size-3.5" aria-hidden /></Button>
                      </span>
                    </li>
                  ))}
                </ul>
              )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="flex-row items-center justify-between">
            <CardTitle className="flex items-center gap-2"><Star className="size-4 text-primary" aria-hidden /> Favorite trips</CardTitle>
            <Count n={f.trips.length} />
          </CardHeader>
          <CardContent className="grid gap-5">
            <form className="flex items-end gap-2 rounded-lg bg-muted/60 p-4" aria-label="Add a trip to favorites" noValidate onSubmit={(e) => { e.preventDefault(); addChosenTrip() }}>
              <div className="flex-1">
                <SelectField label="Choose a trip" value={tripId} onChange={(e) => setTripId(e.target.value)} disabled={myTrips.isLoading}>
                  <option value="">{myTrips.isLoading ? 'Loading trips…' : choices.length === 0 ? 'No more trips to add' : 'Select a trip…'}</option>
                  {choices.map((t) => <option key={t.id} value={t.id}>{t.name} — {t.destination}</option>)}
                </SelectField>
              </div>
              <Button type="submit" disabled={!tripId || addTrip.isPending}><Plus className="size-4" aria-hidden /> Add</Button>
            </form>
            {f.trips.length === 0
              ? <p className="rounded-lg border border-dashed border-border p-6 text-center text-sm text-muted-foreground">No favorite trips yet. Pick one above, or use the Favorite button on a trip.</p>
              : (
                <ul className="grid gap-2.5 text-sm" aria-label="Favorite trips">
                  {f.trips.map((t) => (
                    <li key={t.id} className="flex flex-wrap items-center gap-3 rounded-lg border border-border bg-card p-3 transition-shadow hover:shadow-md">
                      <span className="grid size-10 shrink-0 place-items-center rounded-lg bg-primary/10 text-primary"><Plane className="size-5" aria-hidden /></span>
                      <span className="grid min-w-0 flex-1 gap-0.5">
                        <Link to={`/trips/${t.tripId}`} className="truncate font-medium text-primary hover:underline">{t.name}</Link>
                        <span className="truncate text-muted-foreground">{t.destination} · {formatDate(t.startDate)} – {formatDate(t.endDate)}</span>
                      </span>
                      <span className="flex items-center gap-1">
                        <StatusBadge status={t.status} />
                        <Button size="sm" variant="ghost" aria-label={`Remove ${t.name} from favorites`} disabled={remove.isPending} onClick={() => unsave(t.id, t.name)}>
                          <Trash2 className="size-3.5" aria-hidden /></Button>
                      </span>
                    </li>
                  ))}
                </ul>
              )}
          </CardContent>
        </Card>
      </div>
    </>
  )
}

function Count({ n }: { n: number }) {
  return <span className="rounded-full bg-muted px-2.5 py-0.5 text-xs font-medium text-muted-foreground" aria-label={`${n} saved`}>{n}</span>
}
