import { tripSchema } from './schemas'

const valid = { name: 'Goa', destination: 'Goa, India', startDate: '2027-01-01', endDate: '2027-01-05', budget: 1000, currency: 'INR', groupType: 'Friends', description: '' }
const messages = (v: unknown) => {
  const r = tripSchema.safeParse(v)
  return r.success ? [] : r.error.issues.map((i) => `${i.path.join('.')}: ${i.message}`)
}

describe('tripSchema', () => {
  it('accepts a valid trip', () => expect(messages(valid)).toEqual([]))
  it('allows past dates so finished trips can be logged', () =>
    expect(messages({ ...valid, startDate: '2001-01-01', endDate: '2001-01-02' })).toEqual([]))
  it('allows a zero budget but not a negative or missing one', () => {
    expect(messages({ ...valid, budget: 0 })).toEqual([])
    expect(messages({ ...valid, budget: -1 })[0]).toMatch(/budget/)
    expect(messages({ ...valid, budget: NaN })[0]).toMatch(/budget/)
  })
  it('requires a name and destination', () => {
    expect(messages({ ...valid, name: '  ' })[0]).toMatch(/name/)
    expect(messages({ ...valid, destination: '' })[0]).toMatch(/destination/)
  })
  it('rejects end before start and trips over a year', () => {
    expect(messages({ ...valid, endDate: '2026-12-31' })).toContain('endDate: End date cannot be before the start date')
    expect(messages({ ...valid, endDate: '2027-12-31' })).toEqual([]) // 365 days
    expect(messages({ ...valid, startDate: '2027-01-01', endDate: '2028-01-02' })[0]).toMatch(/at most 366 days/)
  })
  it('checks the currency code and description length', () => {
    expect(messages({ ...valid, currency: 'RS' })[0]).toMatch(/currency/)
    expect(messages({ ...valid, description: 'x'.repeat(2001) })[0]).toMatch(/description/)
  })
})
