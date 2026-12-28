import { useEffect } from 'react'
import { useMatches } from 'react-router-dom'

export const APP_NAME = 'TripMate AI'

/** Route metadata: a page names itself with `handle: { title: '...' }` in the router. */
export interface RouteHandle {
  title?: string
}

/** Sets the browser tab to "<page name> | TripMate AI" from the deepest matching route that has a title. */
export function DocumentTitle() {
  const matches = useMatches()
  const title = [...matches].reverse().map((m) => (m.handle as RouteHandle | undefined)?.title).find(Boolean)

  useEffect(() => {
    document.title = title ? `${title} | ${APP_NAME}` : APP_NAME
  }, [title])

  return null
}
