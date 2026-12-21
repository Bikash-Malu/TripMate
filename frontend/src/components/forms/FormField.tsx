import { useId, type ComponentProps } from 'react'
import { Input } from '@/components/ui/input'

interface Props extends ComponentProps<'input'> {
  label: string
  error?: string | undefined
}

export function FormField({ label, error, ...props }: Props) {
  const id = useId()
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">{label}</label>
      <Input id={id} aria-invalid={!!error} aria-describedby={error ? `${id}-err` : undefined} {...props} />
      {error && <p id={`${id}-err`} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  )
}
