import { Check, Circle, Eye, EyeOff } from 'lucide-react'
import { useId, useState, type ComponentProps } from 'react'
import { Input } from '@/components/ui/input'
import { PASSWORD_RULES, passwordStrength, type PasswordStrength } from '@/features/auth/passwordRules'

interface Props extends Omit<ComponentProps<'input'>, 'type' | 'value'> {
  label: string
  error?: string | undefined
  /** Pass the current value to show the live requirements checklist and strength meter (sign-up, reset). */
  checklistFor?: string
}

const LEVEL: Record<PasswordStrength, { text: string; bars: number; color: string }> = {
  empty: { text: '', bars: 0, color: '' },
  weak: { text: 'Weak', bars: 1, color: 'bg-red-500' },
  fair: { text: 'Fair', bars: 2, color: 'bg-amber-500' },
  good: { text: 'Good', bars: 3, color: 'bg-lime-500' },
  strong: { text: 'Strong', bars: 4, color: 'bg-emerald-500' },
}

/** A password input with a show/hide toggle and, optionally, a live checklist of what the password still needs. */
export function PasswordField({ label, error, checklistFor, ...props }: Props) {
  const id = useId()
  const [visible, setVisible] = useState(false)
  const showChecklist = checklistFor !== undefined
  const value = checklistFor ?? ''
  const { level, met, total } = passwordStrength(value)
  const meter = LEVEL[level]
  const describedBy = [error ? `${id}-err` : null, showChecklist ? `${id}-rules` : null].filter(Boolean).join(' ') || undefined

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">{label}</label>
      <div className="relative">
        <Input id={id} type={visible ? 'text' : 'password'} aria-invalid={!!error} aria-describedby={describedBy} className="pr-11" {...props} />
        <button type="button" onClick={() => setVisible((v) => !v)} aria-pressed={visible}
          // Deliberately does not repeat the field's label, so getByLabel('Password') finds only the input.
          aria-label={visible ? 'Hide characters' : 'Show characters'}
          className="absolute inset-y-0 right-0 grid w-10 place-items-center rounded-r-lg text-muted-foreground hover:text-foreground focus-visible:outline-2 focus-visible:outline-ring">
          {visible ? <EyeOff className="size-4" aria-hidden /> : <Eye className="size-4" aria-hidden />}
        </button>
      </div>

      {showChecklist && (
        <div id={`${id}-rules`} className="grid gap-2 rounded-lg border border-border bg-muted/50 p-3">
          <div className="flex items-center gap-3">
            <div className="grid flex-1 grid-cols-4 gap-1" aria-hidden>
              {[1, 2, 3, 4].map((i) => (
                <span key={i} className={`h-1.5 rounded-full transition-colors duration-300 ${i <= meter.bars ? meter.color : 'bg-border'}`} />
              ))}
            </div>
            <span className="w-14 text-right text-xs font-medium text-muted-foreground" aria-live="polite">
              {meter.text ? `${meter.text}` : ''}
              <span className="sr-only">{met} of {total} requirements met</span>
            </span>
          </div>
          <ul aria-label="Password requirements" className="grid gap-1 text-xs sm:grid-cols-2">
            {PASSWORD_RULES.map((r) => {
              const ok = r.test(value)
              return (
                <li key={r.id} className={`flex items-center gap-1.5 transition-colors ${ok ? 'text-emerald-600 dark:text-emerald-400' : 'text-muted-foreground'}`}>
                  {ok ? <Check className="size-3.5 shrink-0" aria-hidden /> : <Circle className="size-3.5 shrink-0" aria-hidden />}
                  <span>{r.label}</span>
                  <span className="sr-only">{ok ? ' (met)' : ' (not met yet)'}</span>
                </li>
              )
            })}
          </ul>
        </div>
      )}

      {error && <p id={`${id}-err`} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  )
}
