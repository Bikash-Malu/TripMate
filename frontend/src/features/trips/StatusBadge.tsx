import { Archive, CalendarClock, CheckCircle2, CircleDashed, Plane, XCircle, type LucideIcon } from 'lucide-react'
import { cn } from '@/lib/utils'
import type { TripStatus } from './types'

// Meaning is carried by an icon and a word; colour only reinforces it.
const STYLES: Record<TripStatus, { icon: LucideIcon; color: string }> = {
  Planning: { icon: CircleDashed, color: 'text-muted-foreground' },
  Upcoming: { icon: CalendarClock, color: 'text-primary' },
  Ongoing: { icon: Plane, color: 'text-[var(--status-good)]' },
  Completed: { icon: CheckCircle2, color: 'text-muted-foreground' },
  Cancelled: { icon: XCircle, color: 'text-[var(--status-critical)]' },
  Archived: { icon: Archive, color: 'text-muted-foreground' },
}

export function StatusBadge({ status, className }: { status: TripStatus; className?: string }) {
  const { icon: Icon, color } = STYLES[status]
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-full border border-border px-2 py-0.5 text-xs font-medium', className)}>
      <Icon className={cn('size-3.5', color)} aria-hidden />
      {status}
    </span>
  )
}
