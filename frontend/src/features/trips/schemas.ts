import { z } from 'zod'

// UX-level mirror of the server's rules; the backend validates again.
export const MAX_TRIP_DAYS = 366

const dayNumber = (s: string) => {
  const [y, m, d] = s.split('-').map(Number)
  return Math.floor(Date.UTC(y!, (m ?? 1) - 1, d ?? 1) / 86_400_000)
}

export const tripSchema = z
  .object({
    name: z.string().trim().min(1, 'Give your trip a name').max(200, 'Name is too long'),
    destination: z.string().trim().min(1, 'Where are you going?').max(200, 'Destination is too long'),
    startDate: z.string().min(1, 'Choose a start date'),
    endDate: z.string().min(1, 'Choose an end date'),
    budget: z.number({ error: 'Enter a budget (0 if unknown)' }).min(0, 'Budget cannot be negative').max(100_000_000, 'Budget is too large'),
    currency: z.string().regex(/^[A-Za-z]{3}$/, 'Use a 3-letter currency code'),
    groupType: z.string().min(1),
    description: z.string().max(2000, 'Description must be 2000 characters or fewer'),
  })
  .superRefine((v, ctx) => {
    if (!v.startDate || !v.endDate) return
    if (v.endDate < v.startDate) ctx.addIssue({ code: 'custom', path: ['endDate'], message: 'End date cannot be before the start date' })
    else if (dayNumber(v.endDate) - dayNumber(v.startDate) + 1 > MAX_TRIP_DAYS)
      ctx.addIssue({ code: 'custom', path: ['endDate'], message: `A trip can be at most ${MAX_TRIP_DAYS} days long` })
  })
export type TripValues = z.infer<typeof tripSchema>
