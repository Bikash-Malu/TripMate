import { z } from 'zod'

// UX-level mirror of the server's rules; the backend validates again.
export const MAX_DAYS = 14

const toDays = (s: string) => {
  const [y, m, d] = s.split('-').map(Number)
  return Math.floor(Date.UTC(y!, (m ?? 1) - 1, d ?? 1) / 86_400_000)
}
export const todayIso = (now = new Date()) =>
  `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`

export const plannerSchema = z
  .object({
    destination: z.string().trim().min(1, 'Where do you want to go?').max(200, 'Destination is too long'),
    startDate: z.string().min(1, 'Choose a start date'),
    endDate: z.string().min(1, 'Choose an end date'),
    budget: z.number({ error: 'Enter your total budget' }).positive('Budget must be greater than 0').max(100_000_000, 'Budget is too large'),
    currency: z.string().regex(/^[A-Za-z]{3}$/, 'Use a 3-letter currency code'),
    groupType: z.string().min(1),
    travelers: z.number({ error: 'Enter the number of travellers' }).int('Use a whole number').min(1, 'At least 1 traveller').max(20, 'At most 20 travellers'),
    interests: z.array(z.string()).min(1, 'Choose at least one interest').max(8, 'Choose up to 8 interests'),
    pace: z.string().min(1),
    accommodation: z.string().min(1),
    notes: z.string().max(500, 'Notes must be 500 characters or fewer'),
  })
  .superRefine((v, ctx) => {
    if (!v.startDate || !v.endDate) return
    if (v.startDate < todayIso()) ctx.addIssue({ code: 'custom', path: ['startDate'], message: 'Start date cannot be in the past' })
    if (v.endDate < v.startDate) ctx.addIssue({ code: 'custom', path: ['endDate'], message: 'End date cannot be before the start date' })
    else if (toDays(v.endDate) - toDays(v.startDate) + 1 > MAX_DAYS)
      ctx.addIssue({ code: 'custom', path: ['endDate'], message: `AI planning supports trips of up to ${MAX_DAYS} days` })
  })
export type PlannerValues = z.infer<typeof plannerSchema>

export const itemSchema = z.object({
  type: z.string().min(1),
  name: z.string().trim().min(1, 'Name is required').max(200, 'Name is too long'),
  description: z.string().max(1000, 'Description is too long'),
  startTime: z.string().regex(/^([01]\d|2[0-3]):[0-5]\d$/, 'Use HH:mm').or(z.literal('')),
  durationMinutes: z.number({ error: 'Enter minutes' }).int().min(1, 'At least 1 minute').max(1440, 'At most 24 hours').nullable(),
  estimatedCost: z.number({ error: 'Enter a cost' }).min(0, 'Cost cannot be negative').max(10_000_000, 'Cost is too large'),
  address: z.string().max(300, 'Address is too long'),
})
export type ItemValues = z.infer<typeof itemSchema>
