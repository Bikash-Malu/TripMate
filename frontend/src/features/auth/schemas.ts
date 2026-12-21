import { z } from 'zod'
import { PASSWORD_MAX, PASSWORD_RULES } from './passwordRules'

// UX-level mirrors of the server rules; the backend remains the source of truth.
export const passwordSchema = z.string().max(PASSWORD_MAX, 'Password is too long').superRefine((value, ctx) => {
  for (const rule of PASSWORD_RULES) if (!rule.test(value)) ctx.addIssue({ code: 'custom', message: rule.message })
})

const emailSchema = z.string().trim().min(1, 'Email is required').email('Enter a valid email address')

export const loginSchema = z.object({
  email: emailSchema,
  password: z.string().min(1, 'Password is required'),
})
export type LoginValues = z.infer<typeof loginSchema>

export const registerSchema = z
  .object({
    firstName: z.string().trim().min(1, 'First name is required').max(100),
    lastName: z.string().trim().min(1, 'Last name is required').max(100),
    email: emailSchema,
    password: passwordSchema,
    confirmPassword: z.string(),
  })
  .refine((v) => v.password === v.confirmPassword, { path: ['confirmPassword'], message: 'Passwords do not match' })
export type RegisterValues = z.infer<typeof registerSchema>

export const forgotSchema = z.object({ email: emailSchema })
export type ForgotValues = z.infer<typeof forgotSchema>

export const resetSchema = z
  .object({ newPassword: passwordSchema, confirmPassword: z.string() })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'Passwords do not match' })
export type ResetValues = z.infer<typeof resetSchema>

export const profileSchema = z.object({
  firstName: z.string().trim().min(1, 'First name is required').max(100),
  lastName: z.string().trim().min(1, 'Last name is required').max(100),
  phoneNumber: z.string().max(30).regex(/^[0-9+()\-\s]*$/, 'Phone number contains invalid characters'),
  homeCity: z.string().max(100),
  bio: z.string().max(500, 'Bio must be 500 characters or fewer'),
  preferredCurrency: z.string().regex(/^[A-Za-z]{3}$/, 'Use a 3-letter currency code'),
})
export type ProfileValues = z.infer<typeof profileSchema>
