import { ArrowLeft, ArrowUp, Sparkles, Square } from 'lucide-react'
import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { useAuth } from '@/features/auth/AuthProvider'
import { Avatar } from '@/components/ui/avatar'
import { useTrip } from '@/features/trips/useTrips'
import { toApiError } from '@/services/apiClient'
import { assistantApi, type Turn } from './assistantApi'
import { Markdown } from './Markdown'
import { useTypewriter } from './useTypewriter'

export const MAX_MESSAGE = 1000
const MAX_HISTORY = 10
const SUGGESTIONS = ['What should I pack for this trip?', 'Suggest a rainy-day backup for day 1.', 'What local customs should I know?', 'How do I get around at the destination?']

interface ChatTurn extends Turn { /** True while the answer is still being typed out. */ typing?: boolean }

const AiBadge = () => (
  <span className="grid size-8 shrink-0 place-items-center rounded-full bg-primary text-primary-foreground" aria-hidden><Sparkles className="size-4" /></span>
)

/** An assistant answer that types itself out. Formatting is applied to what has been typed so far. */
function AssistantMessage({ turn, onProgress, onDone }: { turn: ChatTurn; onProgress: () => void; onDone: () => void }) {
  const { shown } = useTypewriter(turn.text, !!turn.typing, onDone)
  // Hide a dangling "**" until its closing pair has been typed.
  const safe = (shown.match(/\*\*/g)?.length ?? 0) % 2 ? shown.replace(/\*\*(?!.*\*\*)/s, '') : shown
  useEffect(onProgress, [shown, onProgress])
  return (
    <div className="flex gap-3">
      <AiBadge />
      <div className="min-w-0 flex-1 pt-1">
        <p className="sr-only">Assistant said:</p>
        <Markdown text={safe} />
        {turn.typing && <span className="ml-0.5 inline-block h-4 w-0.5 translate-y-0.5 animate-pulse bg-foreground" aria-hidden />}
      </div>
    </div>
  )
}

/** A chat about one trip. Conversations live only in this page: they are not saved. */
export function AssistantPage() {
  const { tripId = '' } = useParams()
  const { user } = useAuth()
  const trip = useTrip(tripId)
  const [turns, setTurns] = useState<ChatTurn[]>([])
  const [text, setText] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const end = useRef<HTMLDivElement>(null)
  const scrollDown = useCallback(() => { end.current?.scrollIntoView?.({ block: 'end' }) }, [])
  useEffect(scrollDown, [turns.length, busy, scrollDown])

  const typing = turns.some((t) => t.typing)
  const stopTyping = useCallback(() => setTurns((all) => all.map((t) => (t.typing ? { ...t, typing: false } : t))), [])

  const send = async (raw: string) => {
    const message = raw.trim()
    if (!message || busy || typing || message.length > MAX_MESSAGE) return
    const history = turns.slice(-MAX_HISTORY).map(({ role, text: t }) => ({ role, text: t }))
    setTurns([...turns, { role: 'user', text: message }])
    setText(''); setError(null); setBusy(true)
    try {
      const { reply } = await assistantApi.ask(tripId, message, history)
      setTurns((t) => [...t, { role: 'assistant', text: reply, typing: true }])
    } catch (e) {
      setError(toApiError(e).message)
    } finally { setBusy(false) }
  }
  const submit = (e: FormEvent) => { e.preventDefault(); void send(text) }
  const canSend = !busy && !typing && !!text.trim() && text.length <= MAX_MESSAGE

  return (
    // Fills the screen under the top bar; only the conversation scrolls.
    <div className="-m-4 flex h-[calc(100dvh-3.5rem)] flex-col md:-m-8">
      <div className="flex items-center gap-3 border-b border-border px-4 py-3 md:px-8">
        <Link to={`/trips/${tripId}`} aria-label="Back to trip" className="inline-flex size-9 items-center justify-center rounded-lg hover:bg-muted">
          <ArrowLeft className="size-4" aria-hidden />
        </Link>
        <AiBadge />
        <div className="min-w-0">
          <h1 className="truncate text-base font-semibold leading-tight">Ask AI about this trip</h1>
          <p className="truncate text-xs text-muted-foreground">{trip.data?.name ?? ' '}</p>
        </div>
      </div>

      <div role="log" aria-label="Conversation" aria-live="polite" className="flex-1 overflow-y-auto px-4 md:px-8">
        <div className="mx-auto grid w-full max-w-4xl content-start gap-6 py-6">
          {turns.length === 0 && (
            <div className="grid justify-items-center gap-5 py-10 text-center">
              <span className="grid size-14 place-items-center rounded-full bg-primary/10 text-primary"><Sparkles className="size-7" aria-hidden /></span>
              <div>
                <h2 className="text-xl font-semibold">How can I help with {trip.data?.name ?? 'your trip'}?</h2>
                <p className="mx-auto mt-2 max-w-md text-sm text-muted-foreground">Ask about the plan, the destination or what to bring. I can see this trip's destination, dates, budget and itinerary.</p>
              </div>
              <div className="grid w-full max-w-2xl gap-2 sm:grid-cols-2">
                {SUGGESTIONS.map((s) => (
                  <button key={s} type="button" onClick={() => void send(s)}
                    className="rounded-xl border border-border bg-card px-4 py-3 text-left text-sm transition-colors hover:bg-muted focus-visible:outline-2 focus-visible:outline-ring">{s}</button>
                ))}
              </div>
            </div>
          )}

          {turns.map((t, i) => t.role === 'user' ? (
            <div key={i} className="flex items-start justify-end gap-3">
              <div className="max-w-[85%] rounded-2xl rounded-tr-md bg-primary px-4 py-2.5 text-primary-foreground">
                <p className="sr-only">You said:</p>
                <p className="whitespace-pre-wrap text-[0.95rem] leading-relaxed">{t.text}</p>
              </div>
              {user && <Avatar user={user} className="size-8 text-xs" />}
            </div>
          ) : (
            <AssistantMessage key={i} turn={t} onProgress={scrollDown}
              onDone={() => setTurns((all) => all.map((x, j) => (j === i ? { ...x, typing: false } : x)))} />
          ))}

          {busy && (
            <div role="status" aria-label="Thinking" className="flex items-center gap-3">
              <AiBadge />
              <span className="flex gap-1.5" aria-hidden>
                {[0, 150, 300].map((d) => <span key={d} className="size-2 animate-bounce rounded-full bg-muted-foreground" style={{ animationDelay: `${d}ms` }} />)}
              </span>
              <span className="sr-only">Thinking…</span>
            </div>
          )}
          {error && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{error}</p>}
          <div ref={end} />
        </div>
      </div>

      <form onSubmit={submit} noValidate className="border-t border-border bg-background px-4 py-3 md:px-8">
        <div className="mx-auto max-w-4xl">
          <div className="flex items-end gap-2 rounded-2xl border border-border bg-card p-2 shadow-sm focus-within:outline-2 focus-within:outline-ring">
            <label htmlFor="assistant-message" className="sr-only">Your question</label>
            <textarea id="assistant-message" value={text} onChange={(e) => setText(e.target.value)} rows={1} maxLength={MAX_MESSAGE + 200}
              placeholder="Ask a question…" disabled={busy}
              onKeyDown={(e) => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void send(text) } }}
              className="max-h-40 min-h-10 flex-1 resize-none bg-transparent px-2 py-2 text-sm outline-none [field-sizing:content]" />
            {typing ? (
              <Button type="button" size="icon" variant="outline" className="rounded-full" aria-label="Stop typing" onClick={stopTyping}><Square className="size-4 fill-current" aria-hidden /></Button>
            ) : (
              <Button type="submit" size="icon" className="rounded-full" aria-label="Send" disabled={!canSend}><ArrowUp className="size-5" aria-hidden /></Button>
            )}
          </div>
          <p className={`mt-2 text-center text-xs ${text.length > MAX_MESSAGE ? 'text-destructive' : 'text-muted-foreground'}`}>
            {text.length > MAX_MESSAGE ? `${text.length - MAX_MESSAGE} characters too many · ` : text.length > MAX_MESSAGE * 0.8 ? `${text.length}/${MAX_MESSAGE} · ` : ''}
            AI can make mistakes. Check details before you rely on them.</p>
        </div>
      </form>
    </div>
  )
}
