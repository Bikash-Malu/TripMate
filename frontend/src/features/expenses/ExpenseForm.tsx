import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { CATEGORIES, type Category } from '@/features/finance/types'
import type { TripMember } from '@/features/trips/types'
import type { Expense, ExpenseRequest, SplitMode } from './types'

const todayIso = () => new Date().toISOString().slice(0, 10)
const input = 'h-10 rounded-lg border border-border bg-card px-3 font-normal'

interface Props {
  members: TripMember[]
  initial?: Expense
  /** The signed-in member: the default payer. */
  meId: string
  busy: boolean
  onSubmit: (body: ExpenseRequest) => void
  onCancel: () => void
}

/** Add or edit an expense: who paid, what for, and who it is split between (equally, or with exact amounts). */
export function ExpenseForm({ members, initial, meId, busy, onSubmit, onCancel }: Props) {
  const [title, setTitle] = useState(initial?.title ?? '')
  const [category, setCategory] = useState<Category>(initial?.category ?? 'Food')
  const [amount, setAmount] = useState(initial ? String(initial.amount) : '')
  const [paidOn, setPaidOn] = useState(initial?.paidOn ?? todayIso())
  const [paidBy, setPaidBy] = useState(initial?.paidById ?? meId)
  const [note, setNote] = useState(initial?.note ?? '')
  const [mode, setMode] = useState<SplitMode>('Equal')
  const [included, setIncluded] = useState<Set<string>>(new Set(initial ? initial.shares.map((s) => s.userId) : members.map((m) => m.userId)))
  const [exact, setExact] = useState<Record<string, string>>(Object.fromEntries((initial?.shares ?? []).map((s) => [s.userId, String(s.amount)])))

  const total = Number(amount) || 0
  const chosen = members.filter((m) => included.has(m.userId))
  const exactSum = chosen.reduce((s, m) => s + (Number(exact[m.userId]) || 0), 0)
  const exactOff = mode === 'Exact' && Math.abs(exactSum - total) > 0.005
  const valid = title.trim() !== '' && total > 0 && chosen.length > 0 && !exactOff

  const toggle = (id: string) => setIncluded((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n })
  const submit = () => onSubmit({
    title: title.trim(), category, amount: total, paidOn, paidById: paidBy, note: note.trim() || null, splitMode: mode,
    participants: chosen.map((m) => (mode === 'Exact' ? { userId: m.userId, amount: Number(exact[m.userId]) || 0 } : { userId: m.userId })),
  })

  return (
    <form className="grid gap-3 rounded-lg border border-border p-3 text-sm" aria-label={initial ? 'Edit expense' : 'Add expense'}
      onSubmit={(e) => { e.preventDefault(); if (valid) submit() }}>
      <label className="grid gap-1 font-medium">What was it for?
        <input className={input} value={title} maxLength={200} onChange={(e) => setTitle(e.target.value)} /></label>
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="grid gap-1 font-medium">Amount
          <input className={input} type="number" min="0.01" step="0.01" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></label>
        <label className="grid gap-1 font-medium">Category
          <select className={input} value={category} onChange={(e) => setCategory(e.target.value as Category)}>
            {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}</select></label>
        <label className="grid gap-1 font-medium">Date
          <input className={input} type="date" value={paidOn} onChange={(e) => setPaidOn(e.target.value)} /></label>
        <label className="grid gap-1 font-medium">Paid by
          <select className={input} value={paidBy} onChange={(e) => setPaidBy(e.target.value)}>
            {members.map((m) => <option key={m.userId} value={m.userId}>{m.name}{m.userId === meId ? ' (you)' : ''}</option>)}</select></label>
      </div>
      <label className="grid gap-1 font-medium">Note (optional)
        <input className={input} value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} /></label>

      <fieldset className="grid gap-2">
        <legend className="font-medium">Split between</legend>
        <div className="flex gap-4">
          {(['Equal', 'Exact'] as const).map((m) => (
            <label key={m} className="flex items-center gap-1.5">
              <input type="radio" name="split-mode" checked={mode === m} onChange={() => setMode(m)} />{m === 'Equal' ? 'Equally' : 'Exact amounts'}</label>
          ))}
        </div>
        <ul className="grid gap-1.5">
          {members.map((m) => (
            <li key={m.userId} className="flex items-center justify-between gap-2">
              <label className="flex items-center gap-2">
                <input type="checkbox" checked={included.has(m.userId)} onChange={() => toggle(m.userId)} />{m.name}</label>
              {mode === 'Exact' && included.has(m.userId) && (
                <input aria-label={`Amount for ${m.name}`} className="h-8 w-28 rounded-md border border-border bg-card px-2" type="number" min="0" step="0.01"
                  value={exact[m.userId] ?? ''} onChange={(e) => setExact((v) => ({ ...v, [m.userId]: e.target.value }))} />
              )}
            </li>
          ))}
        </ul>
        {mode === 'Exact' && <p role={exactOff ? 'alert' : undefined} className={exactOff ? 'text-destructive' : 'text-muted-foreground'}>
          {exactOff ? `The amounts add up to ${exactSum.toFixed(2)}, not ${total.toFixed(2)}.` : 'The amounts add up to the total.'}</p>}
        {mode === 'Equal' && chosen.length > 0 && total > 0 && <p className="text-muted-foreground">About {(total / chosen.length).toFixed(2)} each.</p>}
      </fieldset>

      <div className="flex gap-2">
        <Button type="submit" disabled={busy || !valid}>{busy ? 'Saving…' : initial ? 'Save changes' : 'Add expense'}</Button>
        <Button variant="ghost" onClick={onCancel}>Cancel</Button>
      </div>
    </form>
  )
}
