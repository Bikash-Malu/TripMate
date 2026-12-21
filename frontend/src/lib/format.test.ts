import { formatMoney, formatMonth, timeAgo } from './format'

describe('format', () => {
  it('formats money in its own currency', () => {
    expect(formatMoney(50000, 'USD')).toContain('50,000')
    expect(formatMoney(1, 'NOPE')).toBe('NOPE 1') // invalid code does not throw
  })
  it('labels months without timezone drift', () => {
    expect(formatMonth('2026-03')).toBe(new Date(2026, 2, 1).toLocaleDateString(undefined, { month: 'short' }))
  })
  it('describes elapsed time', () => {
    const now = Date.parse('2026-01-01T12:00:00Z')
    expect(timeAgo('2026-01-01T11:59:40Z', now)).toBe('just now')
    expect(timeAgo('2026-01-01T11:15:00Z', now)).toBe('45m ago')
    expect(timeAgo('2026-01-01T09:00:00Z', now)).toBe('3h ago')
    expect(timeAgo('2025-12-30T12:00:00Z', now)).toBe('2d ago')
  })
})
