import { budgetBars, paymentStatusBars } from './chartData'

describe('chartData', () => {
  it('keeps only the dominant currency and reports what was left out', () => {
    const r = budgetBars([
      { tripId: '1', tripName: 'A', currency: 'INR', amount: 50000 },
      { tripId: '2', tripName: 'B', currency: 'EUR', amount: 900 },
      { tripId: '3', tripName: 'C', currency: 'INR', amount: 20000 },
    ])
    expect(r.currency).toBe('INR')
    expect(r.omitted).toBe(1)
    expect(r.data.map((d) => d.label)).toEqual(['A', 'C'])
  })

  it('handles no data', () => {
    expect(budgetBars([])).toEqual({ currency: null, omitted: 0, data: [] })
  })

  it('maps payment statuses to reserved status colors and readable labels', () => {
    const [paid, partial] = paymentStatusBars([{ status: 'Paid', count: 2 }, { status: 'PartiallyPaid', count: 1 }])
    expect(paid).toMatchObject({ label: 'Paid', color: 'var(--status-good)' })
    expect(partial?.label).toBe('Partially paid')
  })
})
