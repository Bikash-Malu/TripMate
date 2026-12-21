import { itemSchema, plannerSchema } from './schemas'

const valid = {
  destination: 'Jaipur', startDate: '2099-03-10', endDate: '2099-03-12', budget: 50000, currency: 'INR', groupType: 'Friends',
  travelers: 2, interests: ['Culture'], pace: 'Moderate', accommodation: 'MidRange', notes: '',
}
const messages = (v: unknown) => {
  const r = plannerSchema.safeParse(v)
  return r.success ? [] : r.error.issues.map((i) => `${i.path.join('.')}: ${i.message}`)
}

describe('plannerSchema', () => {
  it('accepts a valid request', () => expect(messages(valid)).toEqual([]))
  it('requires a destination', () => expect(messages({ ...valid, destination: '  ' })[0]).toMatch(/destination/))
  it('rejects past start dates', () => expect(messages({ ...valid, startDate: '2000-01-01', endDate: '2000-01-02' })).toContain('startDate: Start date cannot be in the past'))
  it('rejects end before start', () => expect(messages({ ...valid, endDate: '2099-03-09' })).toContain('endDate: End date cannot be before the start date'))
  it('rejects trips longer than 14 days but allows exactly 14', () => {
    expect(messages({ ...valid, endDate: '2099-03-23' })).toEqual([])
    expect(messages({ ...valid, endDate: '2099-03-24' })[0]).toMatch(/up to 14 days/)
  })
  it('rejects NaN, zero and negative budgets', () => {
    for (const budget of [NaN, 0, -5]) expect(messages({ ...valid, budget }).some((m) => m.startsWith('budget'))).toBe(true)
  })
  it('validates currency, travellers and interests', () => {
    expect(messages({ ...valid, currency: 'RS' })[0]).toMatch(/currency/)
    expect(messages({ ...valid, travelers: 0 })[0]).toMatch(/travelers/)
    expect(messages({ ...valid, travelers: 1.5 })[0]).toMatch(/travelers/)
    expect(messages({ ...valid, interests: [] })[0]).toMatch(/interests/)
    expect(messages({ ...valid, interests: Array.from({ length: 9 }, (_, i) => `i${i}`) })[0]).toMatch(/interests/)
  })
  it('caps notes at 500 characters', () => expect(messages({ ...valid, notes: 'x'.repeat(501) })[0]).toMatch(/notes/))
})

describe('itemSchema', () => {
  const ok = { type: 'Food', name: 'Lunch', description: '', startTime: '13:00', durationMinutes: 60, estimatedCost: 10, address: '' }
  it('accepts a valid item, including blank optional fields', () => {
    expect(itemSchema.safeParse(ok).success).toBe(true)
    expect(itemSchema.safeParse({ ...ok, startTime: '', durationMinutes: null }).success).toBe(true)
  })
  it('rejects bad names, times and costs', () => {
    expect(itemSchema.safeParse({ ...ok, name: ' ' }).success).toBe(false)
    expect(itemSchema.safeParse({ ...ok, startTime: '25:00' }).success).toBe(false)
    expect(itemSchema.safeParse({ ...ok, estimatedCost: -1 }).success).toBe(false)
    expect(itemSchema.safeParse({ ...ok, durationMinutes: 0 }).success).toBe(false)
  })
})
