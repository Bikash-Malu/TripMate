/** Access token lives only in memory (never localStorage) so XSS cannot exfiltrate a persisted token. */
let accessToken: string | null = null
let onSessionLost: (() => void) | null = null

export const tokenStore = {
  get: () => accessToken,
  set: (token: string | null) => { accessToken = token },
  /** AuthProvider registers this so a failed refresh can sign the UI out. */
  setSessionLostHandler: (fn: (() => void) | null) => { onSessionLost = fn },
  notifySessionLost: () => { accessToken = null; onSessionLost?.() },
}
