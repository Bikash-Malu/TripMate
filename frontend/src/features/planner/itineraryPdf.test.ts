import { describe, expect, it } from 'vitest'
import { itinerary } from './fixtures'
import { buildItineraryPdf } from './itineraryPdf'

describe('itinerary PDF', () => {
  it('builds a PDF named after the trip', async () => {
    const { doc, name } = await buildItineraryPdf(itinerary({ tripName: 'Goa: Beach & Fun!' }))
    expect(name).toBe('Goa-Beach-Fun-itinerary.pdf')
    expect(doc.getNumberOfPages()).toBeGreaterThanOrEqual(1)
    expect(doc.output('arraybuffer').byteLength).toBeGreaterThan(500)
  })
})
