import { useId, type ComponentProps } from 'react'
import { cn } from '@/lib/utils'

interface Props extends ComponentProps<'select'> {
  label: string
  error?: string | undefined
}

export function SelectField({ label, error, className, children, ...props }: Props) {
  const id = useId()
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">{label}</label>
      <select
        id={id}
        aria-invalid={!!error}
        aria-describedby={error ? `${id}-err` : undefined}
        className={cn('h-10 w-full rounded-lg border border-border bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-ring aria-invalid:border-destructive', className)}
        {...props}
      >
        {children}
      </select>
      {error && <p id={`${id}-err`} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  )
}
