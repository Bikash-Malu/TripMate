import { formatDate } from '@/lib/format'
import type { Itinerary } from './types'

// The built-in PDF fonts have no currency symbols (e.g. the rupee sign), so amounts are written with the currency code.
const money = (amount: number, currency: string) =>
  `${currency} ${amount.toLocaleString('en-US', { maximumFractionDigits: 2 })}`

const fileName = (it: Itinerary) => `${it.tripName.replace(/[^a-z0-9]+/gi, '-').replace(/^-|-$/g, '') || 'itinerary'}-itinerary.pdf`

/** Builds the itinerary as a PDF. jsPDF is loaded on demand so it does not weigh on the main bundle. */
export async function buildItineraryPdf(it: Itinerary) {
  const { jsPDF } = await import('jspdf')
  const doc = new jsPDF({ unit: 'pt', format: 'a4' })
  const margin = 48
  const width = doc.internal.pageSize.getWidth() - margin * 2
  const bottom = doc.internal.pageSize.getHeight() - margin
  let y = margin

  const write = (text: string, size: number, opts: { bold?: boolean; gap?: number; indent?: number; gray?: boolean } = {}) => {
    doc.setFont('helvetica', opts.bold ? 'bold' : 'normal')
    doc.setFontSize(size)
    doc.setTextColor(opts.gray ? 110 : 20)
    const indent = opts.indent ?? 0
    for (const line of doc.splitTextToSize(text, width - indent) as string[]) {
      if (y + size > bottom) { doc.addPage(); y = margin }
      doc.text(line, margin + indent, y)
      y += size * 1.35
    }
    y += opts.gap ?? 0
  }

  write(it.tripName, 20, { bold: true, gap: 2 })
  write(`${it.destination}  |  ${formatDate(it.startDate)} - ${formatDate(it.endDate)}`, 11, { gray: true, gap: 8 })
  write(it.summary, 11, { gap: 8 })
  write(`Estimated cost: ${money(it.estimatedTotal, it.currency)}    Budget: ${money(it.budget, it.currency)}`, 11, { bold: true, gap: 2 })
  write('Costs are AI estimates, not quotes.', 9, { gray: true, gap: 14 })

  for (const day of it.days) {
    if (y + 60 > bottom) { doc.addPage(); y = margin }
    write(`Day ${day.dayNumber}: ${day.title}`, 14, { bold: true })
    write(`${formatDate(day.date)}  |  ${money(day.estimatedCost, it.currency)}`, 10, { gray: true, gap: 4 })
    if (day.notes) write(day.notes, 10, { gray: true, gap: 4 })
    for (const item of day.items) {
      const time = item.startTime ? `${item.startTime.slice(0, 5)}  ` : ''
      write(`${time}${item.name}  (${item.type}, ${money(item.estimatedCost, it.currency)})`, 11, { bold: true, indent: 8 })
      if (item.description) write(item.description, 10, { indent: 8 })
      if (item.address) write(item.address, 9, { indent: 8, gray: true })
      y += 4
    }
    y += 10
  }
  return { doc, name: fileName(it) }
}

export async function downloadItineraryPdf(it: Itinerary) {
  const { doc, name } = await buildItineraryPdf(it)
  doc.save(name)
}

/** Opens the PDF in a new browser tab so it can be read (and printed) without saving. */
export async function viewItineraryPdf(it: Itinerary) {
  // Open first: browsers only allow a new tab straight after a click, not after an async wait.
  const tab = window.open('', '_blank')
  try {
    const { doc } = await buildItineraryPdf(it)
    const url = URL.createObjectURL(doc.output('blob'))
    if (tab) tab.location.href = url
    else window.location.href = url
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
  } catch (e) {
    tab?.close()
    throw e
  }
}
