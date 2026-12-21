/**
 * The password rules, in one place so the form's checklist and the validation schema can never disagree.
 * The server enforces the same rules (`StrongPassword` in the backend validators) and remains the source of truth.
 */
export interface PasswordRule { id: string; label: string; message: string; test: (value: string) => boolean }

export const PASSWORD_MAX = 128

export const PASSWORD_RULES: readonly PasswordRule[] = [
  { id: 'length', label: 'At least 8 characters', message: 'Password must be at least 8 characters', test: (v) => v.length >= 8 },
  { id: 'upper', label: 'One uppercase letter (A-Z)', message: 'Include an uppercase letter', test: (v) => /[A-Z]/.test(v) },
  { id: 'lower', label: 'One lowercase letter (a-z)', message: 'Include a lowercase letter', test: (v) => /[a-z]/.test(v) },
  { id: 'number', label: 'One number (0-9)', message: 'Include a number', test: (v) => /[0-9]/.test(v) },
  { id: 'special', label: 'One special character (! @ # $ …)', message: 'Include a special character', test: (v) => /[^A-Za-z0-9]/.test(v) },
]

export type PasswordStrength = 'empty' | 'weak' | 'fair' | 'good' | 'strong'

/** How many rules are met, and a plain-word level for them. Length counts, so a very short password is never "good". */
export function passwordStrength(value: string): { met: number; total: number; level: PasswordStrength } {
  const met = PASSWORD_RULES.filter((r) => r.test(value)).length
  const total = PASSWORD_RULES.length
  const level: PasswordStrength = value.length === 0 ? 'empty' : met <= 2 ? 'weak' : met === 3 ? 'fair' : met === 4 ? 'good' : 'strong'
  return { met, total, level }
}
