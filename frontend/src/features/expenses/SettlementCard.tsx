import { CheckCircle2, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { formatDate, formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import type { SettlementSummary, Transfer } from './types'
import { useExpenseMutations } from './useExpenses'

const todayIso = () => new Date().toISOString().slice(0, 10)

export function SettlementCard({ tripId, data, meId, isManager }: { tripId: string; data: SettlementSummary; meId: string; isManager: boolean }) {
  const toast = useToast()
  const { record, voidSettlement } = useExpenseMutations(tripId)
  const [open, setOpen] = useState<Transfer | null>(null)
  const [amount, setAmount] = useState('')
  const money = (n: number) => formatMoney(n, data.currency)
  const fail = (e: unknown) => toast.error(toApiError(e).message)
  const can = (t: Transfer) => data.isOpen && (isManager || t.fromUserId === meId || t.toUserId === meId)

  const start = (t: Transfer) => { setOpen(t); setAmount(String(t.amount)) }
  const submit = () => open && record.mutate(
    { fromUserId: open.fromUserId, toUserId: open.toUserId, amount: Number(amount), paidOn: todayIso(), note: null },
    { onSuccess: () => { toast.success('Payment recorded.'); setOpen(null) }, onError: fail })

  return (
    <Card>
      <CardHeader><CardTitle>Settle up</CardTitle></CardHeader>
      <CardContent className="grid gap-4 text-sm">
        <ul className="divide-y divide-border" aria-label="Balances">
          {data.balances.map((b) => (
            <li key={b.userId} className="flex items-center justify-between gap-2 py-2">
              <span>{b.name}{b.isYou ? <span className="text-muted-foreground"> (you)</span> : null}{!b.isMember ? <span className="text-muted-foreground"> · left the trip</span> : null}</span>
              <span className={b.net < 0 ? 'text-destructive' : undefined}>
                {b.net > 0 ? `is owed ${money(b.net)}` : b.net < 0 ? `owes ${money(-b.net)}` : 'is settled'}</span>
            </li>
          ))}
        </ul>

        {data.isSettled ? (
          <p className="flex items-center gap-2" role="status"><CheckCircle2 className="size-4 text-[var(--status-good)]" aria-hidden /> Everyone is square.</p>
        ) : (
          <div className="grid gap-2">
            <h3 className="font-medium">Suggested payments</h3>
            <ul className="grid gap-2" aria-label="Suggested payments">
              {data.transfers.map((t) => (
                <li key={`${t.fromUserId}-${t.toUserId}`} className="grid gap-2">
                  <span className="flex flex-wrap items-center justify-between gap-2">
                    <span>{t.fromName} pays {t.toName} <strong>{money(t.amount)}</strong></span>
                    {can(t) && open !== t && <Button size="sm" variant="outline" aria-label={`Record payment from ${t.fromName} to ${t.toName}`} onClick={() => start(t)}>Record payment</Button>}
                  </span>
                  {open === t && (
                    <form className="flex flex-wrap items-end gap-2" aria-label="Record settlement payment"
                      onSubmit={(e) => { e.preventDefault(); if (Number(amount) > 0) submit() }}>
                      <label className="grid gap-1 font-medium">Amount paid
                        <input type="number" min="0.01" step="0.01" value={amount} onChange={(e) => setAmount(e.target.value)}
                          className="h-10 w-36 rounded-lg border border-border bg-card px-3 font-normal" /></label>
                      <Button type="submit" size="sm" disabled={record.isPending || !(Number(amount) > 0)}>Save</Button>
                      <Button size="sm" variant="ghost" onClick={() => setOpen(null)}>Cancel</Button>
                    </form>
                  )}
                </li>
              ))}
            </ul>
          </div>
        )}

        {data.settlements.length > 0 && (
          <div className="grid gap-2">
            <h3 className="font-medium">Payments made</h3>
            <ul className="divide-y divide-border text-xs" aria-label="Recorded payments">
              {data.settlements.map((s) => (
                <li key={s.id} className="flex items-center justify-between gap-2 py-2">
                  <span>{s.fromName} paid {s.toName} {money(s.amount)} on {formatDate(s.paidOn)}</span>
                  {s.canVoid && <Button size="sm" variant="ghost" aria-label={`Remove payment of ${money(s.amount)} from ${s.fromName} to ${s.toName}`} disabled={voidSettlement.isPending}
                    onClick={() => voidSettlement.mutate(s.id, { onSuccess: () => toast.success('Payment removed.'), onError: fail })}><Trash2 className="size-3.5" aria-hidden /></Button>}
                </li>
              ))}
            </ul>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
