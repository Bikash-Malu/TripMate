import { AlertTriangle, Download, FileText, RefreshCw } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { Button, buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { formatDate, formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { ItineraryDayCard } from './ItineraryDayCard'
import { downloadItineraryPdf, viewItineraryPdf } from './itineraryPdf'
import { moveToDay, moveWithinDay } from './layout'
import { useItineraryActions, useItineraryQuery } from './useItinerary'

const tripLength = (start: string, end: string) =>
  Math.round((Date.parse(`${end}T00:00:00Z`) - Date.parse(`${start}T00:00:00Z`)) / 86_400_000) + 1

export function ItineraryPage() {
  const { tripId = '' } = useParams()
  const query = useItineraryQuery(tripId)
  const actions = useItineraryActions(tripId)
  const [confirmRegen, setConfirmRegen] = useState(false)
  const [pdfBusy, setPdfBusy] = useState(false)
  const [pdfError, setPdfError] = useState<string | null>(null)

  const runPdf = async (job: () => Promise<void>) => {
    setPdfBusy(true)
    setPdfError(null)
    try { await job() } catch (e) { console.error('PDF export failed', e); setPdfError('We could not create the PDF. Please try again.') } finally { setPdfBusy(false) }
  }

  if (query.isLoading)
    return (
      <div role="status" aria-label="Loading itinerary" className="grid gap-4">
        <Skeleton className="h-10 w-72" /><Skeleton className="h-24" /><Skeleton className="h-48" /><Skeleton className="h-48" />
      </div>
    )

  if (query.isError) {
    const code = toApiError(query.error).code
    const missing = code === 'not_found' || code === 'forbidden'
    return (
      <div className="grid gap-4">
        <ErrorState
          message={missing ? "We couldn't find this itinerary, or you don't have access to it." : 'We could not load this itinerary.'}
          {...(missing ? {} : { onRetry: () => void query.refetch() })}
        />
        <Link to="/planner" className={buttonVariants({ variant: 'outline' })}>Plan a new trip</Link>
      </div>
    )
  }

  const it = query.data
  if (!it) return null
  const canEdit = it.yourRole === 'TripManager'
  const move = (itemId: string, dir: -1 | 1) => { const l = moveWithinDay(it, itemId, dir); if (l) actions.reorder.mutate(l) }
  const moveDay = (itemId: string, dayId: string) => { const l = moveToDay(it, itemId, dayId); if (l) actions.reorder.mutate(l) }
  const overBy = it.estimatedTotal - it.budget

  return (
    <>
      <Link to={`/trips/${tripId}`} className="mb-2 inline-block text-sm text-primary underline">← Back to trip</Link>
      <PageHeader
        title={it.tripName}
        description={`${it.destination} · ${formatDate(it.startDate)} – ${formatDate(it.endDate)}`}
        actions={(
          <div className="flex flex-wrap gap-2">
            <Button variant="outline" onClick={() => void runPdf(() => viewItineraryPdf(it))} disabled={pdfBusy}>
              <FileText className="size-4" aria-hidden /> View PDF
            </Button>
            <Button variant="outline" onClick={() => void runPdf(() => downloadItineraryPdf(it))} disabled={pdfBusy}>
              <Download className="size-4" aria-hidden /> Download PDF
            </Button>
            {canEdit && !confirmRegen && (
              <Button variant="outline" onClick={() => setConfirmRegen(true)} disabled={actions.busy}>
                <RefreshCw className="size-4" aria-hidden /> Regenerate
              </Button>
            )}
          </div>
        )}
      />
      {pdfError && <p role="alert" className="mb-4 rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{pdfError}</p>}

      {actions.regenerate.isPending && (
        <p role="status" className="mb-4 rounded-lg bg-muted p-3 text-sm">Regenerating your itinerary. This can take a little while…</p>
      )}

      {confirmRegen && (
        <div role="alertdialog" aria-label="Confirm regenerate" className="mb-4 flex flex-wrap items-center gap-3 rounded-lg border border-border bg-card p-4 text-sm">
          <p className="flex-1">Regenerating replaces the whole itinerary. Any edits you made will be lost.</p>
          <Button variant="destructive" size="sm" disabled={actions.busy}
            onClick={() => { setConfirmRegen(false); actions.regenerate.mutate() }}>Replace itinerary</Button>
          <Button variant="ghost" size="sm" onClick={() => setConfirmRegen(false)}>Cancel</Button>
        </div>
      )}

      <div className="mb-6 grid gap-4">
        <p className="text-sm">{it.summary}</p>
        <dl className="grid gap-3 text-sm sm:grid-cols-3">
          <div className="rounded-lg border border-border bg-card p-4">
            <dt className="text-muted-foreground">Estimated cost</dt>
            <dd className="text-lg font-semibold tabular-nums">{formatMoney(it.estimatedTotal, it.currency)}</dd>
          </div>
          <div className="rounded-lg border border-border bg-card p-4">
            <dt className="text-muted-foreground">Budget</dt>
            <dd className="text-lg font-semibold tabular-nums">{formatMoney(it.budget, it.currency)}</dd>
            {it.overBudget && (
              <p className="mt-1 flex items-center gap-1 text-xs"><AlertTriangle className="size-3.5 text-[var(--status-warning)]" aria-hidden />Over budget by {formatMoney(overBy, it.currency)}</p>
            )}
          </div>
          <div className="rounded-lg border border-border bg-card p-4">
            <dt className="text-muted-foreground">Version</dt>
            <dd className="text-lg font-semibold">{it.version}</dd>
            <p className="mt-1 text-xs text-muted-foreground">Costs are AI estimates, not quotes.</p>
          </div>
        </dl>

        {it.outOfSync && (
          <p role="note" className="flex items-start gap-2 rounded-lg border border-border bg-card p-3 text-sm">
            <AlertTriangle className="mt-0.5 size-4 shrink-0 text-[var(--status-warning)]" aria-hidden />
            <span>This trip is now {tripLength(it.startDate, it.endDate)} days long but the itinerary covers {it.days.length}. {canEdit ? 'Regenerate it to fit the new dates.' : 'Ask a trip manager to regenerate it.'}</span>
          </p>
        )}
        {!canEdit && <p className="text-sm text-muted-foreground">Only a trip manager can change this itinerary.</p>}
      </div>

      <div className="grid gap-4">
        {it.days.map((day) => (
          <ItineraryDayCard
            key={day.id} day={day} itinerary={it} canEdit={canEdit} busy={actions.busy}
            onMove={move} onMoveToDay={moveDay}
            onUpdate={(itemId, body) => actions.updateItem.mutateAsync({ itemId, body })}
            onAdd={(dayId, body) => actions.addItem.mutateAsync({ dayId, body })}
            onDelete={(itemId) => actions.deleteItem.mutate(itemId)}
          />
        ))}
      </div>
    </>
  )
}
