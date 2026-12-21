import { formatMonth } from '@/lib/format'
import type { BarDatum } from '@/components/common/BarChartCard'
import type { DashboardStatistics } from './types'

export function monthlyTravelBars(points: DashboardStatistics['monthlyTravel']): BarDatum[] {
  return points.map((p) => ({ label: formatMonth(p.month), value: p.trips }))
}

/**
 * Bars sharing one axis must share one currency. Picks the currency with the largest total and reports how many
 * entries were left out, so the UI can say so instead of silently mixing units.
 */
function singleCurrency<T extends { currency: string; amount: number }>(rows: T[]) {
  const totals = new Map<string, number>()
  rows.forEach((r) => totals.set(r.currency, (totals.get(r.currency) ?? 0) + r.amount))
  const currency = [...totals.entries()].sort((a, b) => b[1] - a[1])[0]?.[0] ?? null
  const kept = rows.filter((r) => r.currency === currency)
  return { currency, kept, omitted: rows.length - kept.length }
}

export function budgetBars(rows: DashboardStatistics['budgetDistribution']) {
  const { currency, kept, omitted } = singleCurrency(rows)
  return { currency, omitted, data: kept.map((r): BarDatum => ({ label: r.tripName, value: r.amount })) }
}

export function expenseBars(rows: DashboardStatistics['expenseCategories']) {
  const { currency, kept, omitted } = singleCurrency(rows)
  return { currency, omitted, data: kept.map((r): BarDatum => ({ label: r.category, value: r.amount })) }
}

// Status colors are reserved for state (never series); each bar also carries a text label via the axis.
const STATUS_STYLE: Record<string, { label: string; color: string }> = {
  Paid: { label: 'Paid', color: 'var(--status-good)' },
  PartiallyPaid: { label: 'Partially paid', color: 'var(--status-warning)' },
  Pending: { label: 'Pending', color: 'var(--status-serious)' },
  Cancelled: { label: 'Cancelled', color: 'var(--status-neutral)' },
}

export function paymentStatusBars(rows: DashboardStatistics['paymentStatus']): BarDatum[] {
  return rows.map((r) => {
    const s = STATUS_STYLE[r.status]
    return { label: s?.label ?? r.status, value: r.count, color: s?.color ?? 'var(--status-neutral)' }
  })
}
