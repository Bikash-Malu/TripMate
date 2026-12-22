import { Loader2, MapPin } from 'lucide-react'
import { useEffect, useId, useRef, useState } from 'react'
import { Input } from '@/components/ui/input'
import { cn } from '@/lib/utils'
import { usePlaceSearch } from './usePlaces'

interface Props {
  label: string
  value: string
  onChange: (value: string) => void
  onBlur?: () => void
  placeholder?: string
  error?: string | undefined
}

/**
 * A text field that suggests real places while the user types. Choosing one fills in its full name
 * ("Jaipur, Rajasthan, India"); typing freely still works, so the form never depends on the suggestions.
 */
export function DestinationField({ label, value, onChange, onBlur, placeholder, error }: Props) {
  const id = useId()
  const listId = `${id}-list`
  const [debounced, setDebounced] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const wrapper = useRef<HTMLDivElement>(null)
  const typed = useRef(false) // suggestions only follow typing, not a value the form was given

  useEffect(() => {
    if (!typed.current) return
    const t = setTimeout(() => setDebounced(value), 300)
    return () => clearTimeout(t)
  }, [value])

  const search = usePlaceSearch(debounced)
  const suggestions = search.data ?? []
  const showList = open && value.trim().length >= 2 && suggestions.length > 0

  useEffect(() => {
    const close = (e: MouseEvent) => { if (!wrapper.current?.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('mousedown', close)
    return () => document.removeEventListener('mousedown', close)
  }, [])

  const choose = (label: string) => {
    typed.current = false
    onChange(label)
    setOpen(false)
    setActive(-1)
  }

  const onKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Escape') { setOpen(false); return }
    if (!showList) return
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive((a) => (a + 1) % suggestions.length) }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive((a) => (a <= 0 ? suggestions.length - 1 : a - 1)) }
    else if (e.key === 'Enter' && active >= 0) { e.preventDefault(); choose(suggestions[active]!.label) }
  }

  return (
    <div ref={wrapper} className="relative flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">{label}</label>
      <div className="relative">
        <Input
          id={id} value={value} placeholder={placeholder} autoComplete="off"
          role="combobox" aria-expanded={showList} aria-controls={listId} aria-autocomplete="list"
          aria-activedescendant={active >= 0 ? `${id}-opt-${active}` : undefined}
          aria-invalid={!!error} aria-describedby={error ? `${id}-err` : undefined}
          onChange={(e) => { typed.current = true; onChange(e.target.value); setOpen(true); setActive(-1) }}
          onFocus={() => setOpen(true)} onBlur={onBlur} onKeyDown={onKeyDown}
        />
        {search.isFetching && <Loader2 className="absolute right-3 top-1/2 size-4 -translate-y-1/2 animate-spin text-muted-foreground" aria-hidden />}
      </div>
      {showList && (
        <ul id={listId} role="listbox" aria-label="Suggested places"
          className="absolute left-0 right-0 top-full z-20 mt-1 max-h-64 overflow-auto rounded-lg border border-border bg-card py-1 shadow-lg">
          {suggestions.map((s, i) => (
            <li
              key={`${s.label}-${s.latitude}-${s.longitude}`} id={`${id}-opt-${i}`} role="option" aria-selected={i === active}
              // mousedown (not click) so the choice lands before the input loses focus
              onMouseDown={(e) => { e.preventDefault(); choose(s.label) }}
              className={cn('flex cursor-pointer items-center gap-2 px-3 py-2 text-sm', i === active ? 'bg-muted' : 'hover:bg-muted')}
            >
              <MapPin className="size-4 shrink-0 text-muted-foreground" aria-hidden />
              <span className="truncate">{s.label}</span>
            </li>
          ))}
        </ul>
      )}
      {error && <p id={`${id}-err`} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  )
}
