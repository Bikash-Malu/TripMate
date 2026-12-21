import { Pencil, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { formatDate, formatMoney } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import type { TripMember } from '@/features/trips/types'
import { ExpenseForm } from './ExpenseForm'
import type { Expenses } from './types'
import { useExpenseMutations } from './useExpenses'

export function ExpensesCard({ tripId, data, members, meId }: { tripId: string; data: Expenses; members: TripMember[]; meId: string }) {
  const toast = useToast()
  const { create, update, remove } = useExpenseMutations(tripId)
  const [mode, setMode] = useState<'add' | string | null>(null) // 'add', an expense id being edited, or closed
  const money = (n: number) => formatMoney(n, data.currency)
  const fail = (e: unknown) => toast.error(toApiError(e).message)

  return (
    <Card>
      <CardHeader><CardTitle>Expenses</CardTitle></CardHeader>
      <CardContent className="grid gap-4 text-sm">
        <p>Total spent <strong>{money(data.total)}</strong></p>

        {data.byCategory.length > 0 && (
          <ul className="grid gap-1" aria-label="Spending by category">
            {data.byCategory.map((c) => {
              const over = c.allocated > 0 && c.spent > c.allocated
              return (
                <li key={c.category} className="flex justify-between gap-2">
                  <span>{c.category}</span>
                  <span className={over ? 'font-medium text-destructive' : undefined}>
                    {money(c.spent)}{c.allocated > 0 ? ` of ${money(c.allocated)}` : ''}{over ? ' · over budget' : ''}</span>
                </li>
              )
            })}
          </ul>
        )}

        {data.isOpen && mode !== 'add' && <div><Button size="sm" variant="outline" onClick={() => setMode('add')}><Plus className="size-4" aria-hidden /> Add expense</Button></div>}
        {mode === 'add' && (
          <ExpenseForm members={members} meId={meId} busy={create.isPending} onCancel={() => setMode(null)}
            onSubmit={(body) => create.mutate(body, { onSuccess: () => { toast.success('Expense added.'); setMode(null) }, onError: fail })} />
        )}

        {data.expenses.length === 0 ? <p className="text-muted-foreground">No expenses yet. Add what the group spends and the app works out who owes whom.</p> : (
          <ul className="divide-y divide-border" aria-label="Expenses">
            {data.expenses.map((e) => (
              <li key={e.id} className="grid gap-1 py-3">
                {mode === e.id ? (
                  <ExpenseForm members={members} meId={meId} initial={e} busy={update.isPending} onCancel={() => setMode(null)}
                    onSubmit={(body) => update.mutate({ id: e.id, body }, { onSuccess: () => { toast.success('Expense updated.'); setMode(null) }, onError: fail })} />
                ) : (
                  <>
                    <div className="flex items-start justify-between gap-2">
                      <span className="font-medium">{e.title}</span>
                      <span className="font-medium">{money(e.amount)}</span>
                    </div>
                    <p className="text-xs text-muted-foreground">{e.category} · {formatDate(e.paidOn)} · paid by {e.paidByName}{e.note ? ` · ${e.note}` : ''}</p>
                    <p className="text-xs text-muted-foreground">Split: {e.shares.map((s) => `${s.name} ${money(s.amount)}`).join(', ')}</p>
                    {e.canEdit && (
                      <div className="flex gap-1">
                        <Button size="sm" variant="ghost" aria-label={`Edit ${e.title}`} onClick={() => setMode(e.id)}><Pencil className="size-3.5" aria-hidden /></Button>
                        <Button size="sm" variant="ghost" aria-label={`Delete ${e.title}`} disabled={remove.isPending}
                          onClick={() => remove.mutate(e.id, { onSuccess: () => toast.success('Expense removed.'), onError: fail })}><Trash2 className="size-3.5" aria-hidden /></Button>
                      </div>
                    )}
                  </>
                )}
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
