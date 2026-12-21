import { useEffect, useMemo, useRef } from 'react'

/** Returns a stable function that runs `fn` after `delayMs` of quiet. Pending calls are dropped on unmount. */
export function useDebouncedCallback<A extends unknown[]>(fn: (...args: A) => void, delayMs: number) {
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined)
  const latest = useRef(fn)
  useEffect(() => { latest.current = fn })
  useEffect(() => () => clearTimeout(timer.current), [])
  return useMemo(() => (...args: A) => {
    clearTimeout(timer.current)
    timer.current = setTimeout(() => latest.current(...args), delayMs)
  }, [delayMs])
}
