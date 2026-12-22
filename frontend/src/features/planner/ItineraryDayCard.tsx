import { ArrowDown, ArrowUp, Clock, ExternalLink, MapPin, Pencil, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { googleMapsUrl } from '@/features/places/mapsUrl'
import { PlaceImage } from '@/features/places/PlaceImage'
import { formatDate, formatMoney } from '@/lib/format'
import { ItemForm } from './ItemForm'
import type { ItemInput, Itinerary, ItineraryDay, ItineraryItem } from './types'

interface Props {
  day: ItineraryDay
  itinerary: Itinerary
  canEdit: boolean
  busy: boolean
  onMove: (itemId: string, direction: -1 | 1) => void
  onMoveToDay: (itemId: string, dayId: string) => void
  onUpdate: (itemId: string, body: ItemInput) => Promise<unknown>
  onDelete: (itemId: string) => void
  onAdd: (dayId: string, body: ItemInput) => Promise<unknown>
}

export function ItineraryDayCard({ day, itinerary, canEdit, busy, onMove, onMoveToDay, onUpdate, onDelete, onAdd }: Props) {
  const [editingId, setEditingId] = useState<string | null>(null)
  const [confirmingId, setConfirmingId] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const { currency } = itinerary

  return (
    <Card aria-labelledby={`day-${day.id}`}>
      <CardHeader className="flex-row items-start justify-between gap-3">
        <div>
          <CardTitle id={`day-${day.id}`}>Day {day.dayNumber} · {day.title}</CardTitle>
          <p className="text-sm text-muted-foreground">{formatDate(day.date)}{day.notes ? ` · ${day.notes}` : ''}</p>
        </div>
        <p className="text-sm font-medium tabular-nums" aria-label={`Estimated cost for day ${day.dayNumber}`}>{formatMoney(day.estimatedCost, currency)}</p>
      </CardHeader>
      <CardContent>
        <ol className="divide-y divide-border">
          {day.items.map((item, index) => (
            <li key={item.id} className="py-3">
              {editingId === item.id ? (
                <ItemForm
                  item={item} submitLabel="Save changes" busy={busy}
                  onCancel={() => setEditingId(null)}
                  onSubmit={(body) => { void onUpdate(item.id, body).then(() => setEditingId(null), () => undefined) }}
                />
              ) : (
                <ItemRow
                  item={item} destination={itinerary.destination} currency={currency} canEdit={canEdit} busy={busy}
                  isFirst={index === 0} isLast={index === day.items.length - 1}
                  otherDays={itinerary.days.filter((d) => d.id !== day.id)}
                  confirming={confirmingId === item.id}
                  onMove={(dir) => onMove(item.id, dir)}
                  onMoveToDay={(dayId) => onMoveToDay(item.id, dayId)}
                  onEdit={() => setEditingId(item.id)}
                  onAskDelete={() => setConfirmingId(item.id)}
                  onCancelDelete={() => setConfirmingId(null)}
                  onConfirmDelete={() => { setConfirmingId(null); onDelete(item.id) }}
                />
              )}
            </li>
          ))}
        </ol>
        {day.items.length === 0 && <p className="py-3 text-sm text-muted-foreground">Nothing planned for this day.</p>}

        {canEdit && (adding ? (
          <div className="mt-3">
            <ItemForm
              submitLabel="Add stop" busy={busy} onCancel={() => setAdding(false)}
              onSubmit={(body) => { void onAdd(day.id, body).then(() => setAdding(false), () => undefined) }}
            />
          </div>
        ) : (
          <Button variant="ghost" size="sm" className="mt-2" onClick={() => setAdding(true)} disabled={busy}>
            <Plus className="size-4" aria-hidden /> Add stop to day {day.dayNumber}
          </Button>
        ))}
      </CardContent>
    </Card>
  )
}

interface RowProps {
  item: ItineraryItem
  destination: string
  currency: string
  canEdit: boolean
  busy: boolean
  isFirst: boolean
  isLast: boolean
  otherDays: ItineraryDay[]
  confirming: boolean
  onMove: (direction: -1 | 1) => void
  onMoveToDay: (dayId: string) => void
  onEdit: () => void
  onAskDelete: () => void
  onCancelDelete: () => void
  onConfirmDelete: () => void
}

function ItemRow(p: RowProps) {
  const { item } = p
  // Pictures come from Wikipedia, which knows sights and activities, not restaurants or taxis.
  const showPicture = item.type === 'Attraction' || item.type === 'Activity'
  const meta = [item.startTime, item.durationMinutes ? `${item.durationMinutes} min` : null].filter(Boolean).join(' · ')
  return (
    <div className="flex flex-col gap-2 sm:flex-row sm:items-start sm:justify-between">
      {showPicture && <PlaceImage query={`${item.name} ${p.destination}`} className="h-24 w-full sm:h-16 sm:w-24" />}
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <span className="font-medium">{item.name}</span>
          <span className="rounded-md bg-muted px-1.5 py-0.5 text-xs text-muted-foreground">{item.type}</span>
        </div>
        {item.description && <p className="mt-0.5 text-sm text-muted-foreground">{item.description}</p>}
        <div className="mt-1 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
          {meta && <span className="inline-flex items-center gap-1"><Clock className="size-3.5" aria-hidden />{meta}</span>}
          {item.address && <span className="inline-flex items-center gap-1"><MapPin className="size-3.5" aria-hidden />{item.address}</span>}
          <a
            href={googleMapsUrl(item.name, item.address ?? p.destination)} target="_blank" rel="noopener noreferrer"
            aria-label={`Open ${item.name} in Google Maps`}
            className="inline-flex items-center gap-1 text-primary hover:underline"
          >
            <ExternalLink className="size-3.5" aria-hidden />Open in Maps
          </a>
        </div>
      </div>

      <div className="flex shrink-0 flex-col items-start gap-2 sm:items-end">
        <span className="text-sm tabular-nums">{formatMoney(item.estimatedCost, p.currency)}</span>
        {p.canEdit && (p.confirming ? (
          <div className="flex items-center gap-1 text-sm" role="group" aria-label={`Confirm deleting ${item.name}`}>
            <span>Delete?</span>
            <Button size="sm" variant="destructive" onClick={p.onConfirmDelete} disabled={p.busy}>Yes, delete {item.name}</Button>
            <Button size="sm" variant="ghost" onClick={p.onCancelDelete}>Keep</Button>
          </div>
        ) : (
          <div className="flex flex-wrap items-center gap-1">
            <Button size="icon" variant="ghost" className="size-8" aria-label={`Move ${item.name} up`} disabled={p.busy || p.isFirst} onClick={() => p.onMove(-1)}>
              <ArrowUp className="size-4" aria-hidden />
            </Button>
            <Button size="icon" variant="ghost" className="size-8" aria-label={`Move ${item.name} down`} disabled={p.busy || p.isLast} onClick={() => p.onMove(1)}>
              <ArrowDown className="size-4" aria-hidden />
            </Button>
            {p.otherDays.length > 0 && (
              <select
                aria-label={`Move ${item.name} to another day`} value="" disabled={p.busy}
                onChange={(e) => { if (e.target.value) p.onMoveToDay(e.target.value) }}
                className="h-8 rounded-lg border border-border bg-card px-2 text-xs"
              >
                <option value="">Move to…</option>
                {p.otherDays.map((d) => <option key={d.id} value={d.id}>Day {d.dayNumber}</option>)}
              </select>
            )}
            <Button size="icon" variant="ghost" className="size-8" aria-label={`Edit ${item.name}`} disabled={p.busy} onClick={p.onEdit}>
              <Pencil className="size-4" aria-hidden />
            </Button>
            <Button size="icon" variant="ghost" className="size-8" aria-label={`Delete ${item.name}`} disabled={p.busy} onClick={p.onAskDelete}>
              <Trash2 className="size-4" aria-hidden />
            </Button>
          </div>
        ))}
      </div>
    </div>
  )
}
