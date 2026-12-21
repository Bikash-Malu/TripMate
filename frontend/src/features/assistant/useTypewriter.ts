import { useEffect, useState } from 'react'

const TICK_MS = 16

/**
 * Reveals `text` a few characters at a time, like a chat assistant typing. A long answer takes about two seconds,
 * not minutes. With `enabled` false (or reduced motion) the whole text is shown at once.
 */
export function useTypewriter(text: string, enabled: boolean, onDone?: () => void) {
  const reduced = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  const [count, setCount] = useState(enabled && !reduced ? 0 : text.length)

  useEffect(() => {
    if (!enabled || reduced) return
    const step = Math.max(2, Math.ceil(text.length / 120))
    const timer = setInterval(() => {
      setCount((c) => {
        const next = Math.min(text.length, c + step)
        if (next >= text.length) clearInterval(timer)
        return next
      })
    }, TICK_MS)
    return () => clearInterval(timer)
  }, [text, enabled, reduced])

  const animating = enabled && !reduced
  const visible = animating ? count : text.length
  const done = visible >= text.length
  useEffect(() => { if (done && enabled) onDone?.() }, [done, enabled, onDone])
  return { shown: text.slice(0, visible), done }
}
