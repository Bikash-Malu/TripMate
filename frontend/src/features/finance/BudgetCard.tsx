import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { CATEGORIES, type Budget, type Category } from './types'
import { useFinanceMutations } from './useFinance'

export function BudgetCard({ tripId, budget }: { tripId: string; budget: Budget }) {
  const toast = useToast()
  const { setBudget } = useFinanceMutations(tripId)
  const [editing, setEditing] = useState(false)
  const [values, setValues] = useState<Record<string, string>>({})
  const money = (n: number) => formatMoney(n, budget.currency)

  const startEdit = () => {
    setValues(Object.fromEntries(budget.allocations.map((a) => [a.category, String(a.amount)])))
    setEditing(true)
  }
  const entries = CATEGORIES.map((c) => ({ category: c as Category, amount: Number(values[c] || 0) })).filter((e) => e.amount > 0)
  const sum = entries.reduce((s, e) => s + e.amount, 0)
  const invalid = CATEGORIES.some((c) => values[c] !== undefined && values[c] !== '' && !(Number(values[c]) >= 0))
  const over = sum > budget.totalBudget

  const save = () => setBudget.mutate(entries, {
    onSuccess: () => { toast.success('Budget breakdown saved.'); setEditing(false) },
    onError: (e) => toast.error(toApiError(e).message),
  })

  return (
    <Card>
      <CardHeader><CardTitle>Budget</CardTitle></CardHeader>
      <CardContent className="grid gap-4 text-sm">
        <dl className="grid gap-3 sm:grid-cols-3">
          <div><dt className="text-muted-foreground">Trip budget</dt><dd className="font-medium">{money(budget.totalBudget)}</dd></div>
          <div><dt className="text-muted-foreground">Allocated</dt><dd className="font-medium">{money(budget.allocated)}</dd></div>
          <div><dt className="text-muted-foreground">Not yet allocated</dt><dd className="font-medium">{money(budget.unallocated)}</dd></div>
        </dl>

        {!editing && (budget.allocations.length === 0
          ? <p className="text-muted-foreground">No breakdown yet. Split the budget by category to see where the money is meant to go.</p>
          : (
            <ul className="grid gap-2" aria-label="Budget breakdown">
              {budget.allocations.map((a) => (
                <li key={a.category} className="grid gap-1">
                  <span className="flex justify-between"><span>{a.category}</span><span>{money(a.amount)} · {a.percentOfBudget}%</span></span>
                  <span className="h-2 overflow-hidden rounded-full bg-muted" aria-hidden>
                    <span className="block h-full rounded-full bg-primary" style={{ width: `${Math.min(100, a.percentOfBudget)}%` }} />
                  </span>
                </li>
              ))}
            </ul>
          ))}

        {editing && (
          <form className="grid gap-3" aria-label="Edit budget breakdown" onSubmit={(e) => { e.preventDefault(); if (!invalid && !over) save() }}>
            <div className="grid gap-3 sm:grid-cols-2">
              {CATEGORIES.map((c) => (
                <label key={c} className="grid gap-1.5 text-sm font-medium">{c}
                  <input type="number" min="0" step="0.01" inputMode="decimal" value={values[c] ?? ''} placeholder="0"
                    onChange={(e) => setValues((v) => ({ ...v, [c]: e.target.value }))}
                    className="h-10 rounded-lg border border-border bg-card px-3 font-normal" />
                </label>
              ))}
            </div>
            <p className={over ? 'text-destructive' : 'text-muted-foreground'} role={over ? 'alert' : undefined}>
              {over ? `That is ${money(sum - budget.totalBudget)} more than the trip budget.` : `${money(budget.totalBudget - sum)} left unallocated.`}
            </p>
            <div className="flex gap-2">
              <Button type="submit" disabled={setBudget.isPending || over || invalid}>{setBudget.isPending ? 'Saving…' : 'Save breakdown'}</Button>
              <Button variant="ghost" onClick={() => setEditing(false)}>Cancel</Button>
            </div>
          </form>
        )}

        {budget.canManage && !editing && <div><Button size="sm" variant="outline" onClick={startEdit}>{budget.allocations.length ? 'Edit breakdown' : 'Set breakdown'}</Button></div>}
      </CardContent>
    </Card>
  )
}
