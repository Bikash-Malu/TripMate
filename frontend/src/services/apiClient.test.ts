import { AxiosError, type AxiosResponse } from 'axios'
import { toApiError, unwrap } from './apiClient'

const axiosFail = (data?: unknown) =>
  new AxiosError('fail', '400', undefined, undefined, data ? ({ data } as AxiosResponse) : undefined)

describe('apiClient helpers', () => {
  it('unwrap returns data on success', async () => {
    await expect(unwrap(Promise.resolve({ data: { success: true, data: 7, error: null } }))).resolves.toBe(7)
  })

  it('unwrap throws the server ApiError on failure', async () => {
    const error = { code: 'not_found', message: 'nope' }
    await expect(unwrap(Promise.resolve({ data: { success: false, data: null, error } }))).rejects.toEqual(error)
  })

  it('toApiError reads the server envelope', () => {
    const e = toApiError(axiosFail({ success: false, data: null, error: { code: 'forbidden', message: 'no' } }))
    expect(e.code).toBe('forbidden')
  })

  it('toApiError reports network failures', () => {
    expect(toApiError(axiosFail()).code).toBe('network_error')
  })
})

describe('toApiError', () => {
  it('returns an ApiError unchanged, so it is safe to apply twice', async () => {
    const { toApiError } = await import('./apiClient')
    const e = { code: 'not_configured', message: 'AI is not configured.' }
    expect(toApiError(e)).toBe(e)
    expect(toApiError(toApiError(e))).toBe(e)
  })
  it('does not mistake a plain Error for an ApiError', async () => {
    const { toApiError } = await import('./apiClient')
    expect(toApiError(new Error('boom')).code).toBe('unknown')
  })
})
