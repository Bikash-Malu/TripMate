import { CheckCircle2, CircleDashed, CircleDollarSign, CircleHelp, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { formatDate, formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import type { Contribution, Contributions, ContributionStatus } from './types'
import { useFinanceMutations } from './useFinance'

// Meaning is carried by an icon and a word; colour only reinforces it.
const STATUS: Record<ContributionStatus, { label: string; icon: typeof CheckCircle2 }> = {
  NotSet: { label: 'Not set', icon: CircleHelp },
  Pending: { label: 'Pending', icon: CircleDashed },
  PartiallyPaid: { label: 'Partly paid', icon: CircleDollarSign },
  Paid: { label: 'Paid', icon: CheckCircle2 },
}
const todayIso = () => new Date().toISOString().slice(0, 10)

export function ContributionsCard({ tripId, data }: { tripId: string; data: Contributions }) {
  const toast = useToast()
  const { splitEqually, setTarget, pay, voidPayment } = useFinanceMutations(tripId)
  const [paying, setPaying] = useState<string | null>(null)
  const [targeting, setTargeting] = useState<string | null>(null)
  const [amount, setAmount] = useState('')
  const [date, setDate] = useState(todayIso())
  const [note, setNote] = useState('')
  const [target, setTargetValue] = useState('')
  const money = (n: number) => formatMoney(n, data.currency)
  const fail = (e: unknown) => toast.error(toApiError(e).message)
  const pct = data.totalTarget > 0 ? Math.min(100, Math.round((data.totalPaid / data.totalTarget) * 100)) : 0

  const submitPayment = (m: Contribution) => pay.mutate({ userId: m.userId, amount: Number(amount), paidOn: date, note: note.trim() || null }, {
    onSuccess: () => { toast.success('Payment recorded.'); setPaying(null); setAmount(''); setNote('') }, onError: fail,
  })
  const submitTarget = (m: Contribution) => setTarget.mutate({ userId: m.userId, target: Number(target) }, {
    onSuccess: () => { toast.success(`${m.name}'s contribution saved.`); setTargeting(null) }, onError: fail,
  })

  return (
    <Card>
      <CardHeader><CardTitle>Contributions</CardTitle></CardHeader>
      <CardContent className="grid gap-4 text-sm">
        <dl className="grid gap-3 sm:grid-cols-3">
          <div><dt className="text-muted-foreground">To collect</dt><dd className="font-medium">{money(data.totalTarget)}</dd></div>
          <div><dt className="text-muted-foreground">Paid so far</dt><dd className="font-medium">{money(data.totalPaid)}</dd></div>
          <div><dt className="text-muted-foreground">Outstanding</dt><dd className="font-medium">{money(data.totalOutstanding)}</dd></div>
        </dl>
        <div role="progressbar" aria-label="Collected" aria-valuenow={pct} aria-valuemin={0} aria-valuemax={100} className="h-2 overflow-hidden rounded-full bg-muted">
          <div className="h-full rounded-full bg-primary" style={{ width: `${pct}%` }} />
        </div>
        {data.totalTarget !== data.totalBudget && data.totalTarget > 0 && (
          <p role="note" className="text-muted-foreground">Contributions add up to {money(data.totalTarget)}; the trip budget is {money(data.totalBudget)}.</p>
        )}
        {data.canManage && (
          <div><Button size="sm" variant="outline" disabled={splitEqually.isPending}
            onClick={() => splitEqually.mutate(undefined, { onSuccess: () => toast.success('Budget split equally.'), onError: fail })}>
            Split budget equally</Button></div>
        )}

        <ul className="divide-y divide-border" aria-label="Member contributions">
          {data.members.map((m) => {
            const S = STATUS[m.status]
            const canPay = data.isOpen && m.isSet && m.outstanding > 0 && (data.canManage || m.isYou)
            return (
              <li key={m.userId} className="grid gap-2 py-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-medium">{m.name}{m.isYou ? <span className="text-muted-foreground"> (you)</span> : null}</span>
                  <span className="inline-flex items-center gap-1 rounded-full border border-border px-2 py-0.5 text-xs font-medium">
                    <S.icon className="size-3.5" aria-hidden />{S.label}</span>
                </div>
                {m.isSet && <p className="text-muted-foreground">{money(m.paid)} of {money(m.target)} paid{m.outstanding > 0 ? ` · ${money(m.outstanding)} to go` : ''}</p>}

                {m.payments.length > 0 && (
                  <ul className="grid gap-1 text-xs" aria-label={`Payments by ${m.name}`}>
                    {m.payments.map((p) => (
                      <li key={p.id} className="flex items-center justify-between gap-2">
                        <span>{money(p.amount)} on {formatDate(p.paidOn)}{p.note ? ` · ${p.note}` : ''}
                          <span className="text-muted-foreground"> · recorded by {p.recordedByName}</span></span>
                        {data.isOpen && (data.canManage || m.isYou) && (
                          <Button size="sm" variant="ghost" aria-label={`Remove payment of ${money(p.amount)} for ${m.name}`} disabled={voidPayment.isPending}
                            onClick={() => voidPayment.mutate({ userId: m.userId, paymentId: p.id }, { onSuccess: () => toast.success('Payment removed.'), onError: fail })}>
                            <Trash2 className="size-3.5" aria-hidden /></Button>
                        )}
                      </li>
                    ))}
                  </ul>
                )}

                {paying === m.userId && (
                  <form className="grid gap-2 rounded-lg border border-border p-3" aria-label={`Record payment for ${m.name}`}
                    onSubmit={(e) => { e.preventDefault(); if (Number(amount) > 0) submitPayment(m) }}>
                    <label className="grid gap-1 font-medium">Amount
                      <input type="number" min="0.01" step="0.01" max={m.outstanding} value={amount} onChange={(e) => setAmount(e.target.value)}
                        className="h-10 rounded-lg border border-border bg-card px-3 font-normal" /></label>
                    <label className="grid gap-1 font-medium">Date
                      <input type="date" value={date} onChange={(e) => setDate(e.target.value)} className="h-10 rounded-lg border border-border bg-card px-3 font-normal" /></label>
                    <label className="grid gap-1 font-medium">Note (optional)
                      <input type="text" maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} className="h-10 rounded-lg border border-border bg-card px-3 font-normal" /></label>
                    <div className="flex gap-2">
                      <Button type="submit" size="sm" disabled={pay.isPending || !(Number(amount) > 0)}>{pay.isPending ? 'Saving…' : 'Save payment'}</Button>
                      <Button size="sm" variant="ghost" onClick={() => setPaying(null)}>Cancel</Button>
                    </div>
                  </form>
                )}

                {targeting === m.userId && (
                  <form className="flex flex-wrap items-end gap-2" aria-label={`Set contribution for ${m.name}`}
                    onSubmit={(e) => { e.preventDefault(); if (target !== '' && Number(target) >= 0) submitTarget(m) }}>
                    <label className="grid gap-1 font-medium">Contribution
                      <input type="number" min="0" step="0.01" value={target} onChange={(e) => setTargetValue(e.target.value)}
                        className="h-10 w-36 rounded-lg border border-border bg-card px-3 font-normal" /></label>
                    <Button type="submit" size="sm" disabled={setTarget.isPending || target === ''}>Save</Button>
                    <Button size="sm" variant="ghost" onClick={() => setTargeting(null)}>Cancel</Button>
                  </form>
                )}

                {paying !== m.userId && targeting !== m.userId && (canPay || (data.canManage && data.isOpen)) && (
                  <div className="flex gap-2">
                    {canPay && <Button size="sm" variant="outline" aria-label={`Record payment for ${m.name}`}
                      onClick={() => { setPaying(m.userId); setTargeting(null); setAmount(String(m.outstanding)) }}>Record payment</Button>}
                    {data.canManage && <Button size="sm" variant="ghost" aria-label={`Set contribution for ${m.name}`}
                      onClick={() => { setTargeting(m.userId); setPaying(null); setTargetValue(m.isSet ? String(m.target) : '') }}>{m.isSet ? 'Change amount' : 'Set amount'}</Button>}
                  </div>
                )}
              </li>
            )
          })}
        </ul>
      </CardContent>
    </Card>
  )
}
