import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { FormField } from '@/components/forms/FormField'
import { SelectField } from '@/components/forms/SelectField'
import { Button } from '@/components/ui/button'
import { itemSchema, type ItemValues } from './schemas'
import { ITEM_TYPES, type ItemInput, type ItemType, type ItineraryItem } from './types'

interface Props {
  item?: ItineraryItem
  submitLabel: string
  busy: boolean
  onSubmit: (input: ItemInput) => void
  onCancel: () => void
}

export function ItemForm({ item, submitLabel, busy, onSubmit, onCancel }: Props) {
  const { register, handleSubmit, formState: { errors } } = useForm<ItemValues>({
    resolver: zodResolver(itemSchema),
    defaultValues: {
      type: item?.type ?? 'Attraction',
      name: item?.name ?? '',
      description: item?.description ?? '',
      startTime: item?.startTime ?? '',
      durationMinutes: item?.durationMinutes ?? null,
      estimatedCost: item?.estimatedCost ?? 0,
      address: item?.address ?? '',
    },
  })

  const submit = handleSubmit((v) =>
    onSubmit({
      type: v.type as ItemType,
      name: v.name.trim(),
      description: v.description.trim() || null,
      startTime: v.startTime || null,
      durationMinutes: v.durationMinutes,
      estimatedCost: v.estimatedCost,
      address: v.address.trim() || null,
    }),
  )

  return (
    <form onSubmit={submit} noValidate aria-label={item ? `Edit ${item.name}` : 'Add a stop'} className="grid gap-3 rounded-lg border border-border bg-muted/40 p-4 sm:grid-cols-2">
      <FormField label="Name" error={errors.name?.message} {...register('name')} />
      <SelectField label="Type" error={errors.type?.message} {...register('type')}>
        {ITEM_TYPES.map((t) => <option key={t} value={t}>{t}</option>)}
      </SelectField>
      <FormField label="Start time (HH:mm)" placeholder="09:30" error={errors.startTime?.message} {...register('startTime')} />
      <FormField
        label="Duration (minutes)" type="number" inputMode="numeric" error={errors.durationMinutes?.message}
        {...register('durationMinutes', { setValueAs: (v: string) => (v === '' || v == null ? null : Number(v)) })}
      />
      <FormField label="Estimated cost" type="number" step="0.01" min="0" error={errors.estimatedCost?.message} {...register('estimatedCost', { valueAsNumber: true })} />
      <FormField label="Address (optional)" error={errors.address?.message} {...register('address')} />
      <div className="sm:col-span-2">
        <FormField label="Description (optional)" error={errors.description?.message} {...register('description')} />
      </div>
      <div className="flex gap-2 sm:col-span-2">
        <Button type="submit" size="sm" disabled={busy}>{busy ? 'Saving…' : submitLabel}</Button>
        <Button size="sm" variant="ghost" onClick={onCancel} disabled={busy}>Cancel</Button>
      </div>
    </form>
  )
}
