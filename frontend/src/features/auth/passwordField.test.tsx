import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderApp } from '@/tests/renderApp'
import { PASSWORD_RULES, passwordStrength } from './passwordRules'
import { passwordSchema } from './schemas'

describe('password rules', () => {
  it.each([
    ['', 'empty', 0],
    ['abc', 'weak', 2 - 1],
    ['abcdefgh', 'weak', 2],
    ['Abcdefgh', 'fair', 3],
    ['Abcdefg1', 'good', 4],
    ['Abcdef1!', 'strong', 5],
  ] as const)('%j is %s', (value, level, met) => {
    const s = passwordStrength(value)
    expect(s.level).toBe(level)
    expect(s.met).toBe(met)
  })

  it('the schema and the checklist agree on every rule', () => {
    for (const rule of PASSWORD_RULES) {
      // A password that fails only this rule.
      const only = { length: 'Ab1!', upper: 'abcdef1!', lower: 'ABCDEF1!', number: 'Abcdefg!', special: 'Abcdefg1' }[rule.id]!
      const res = passwordSchema.safeParse(only)
      expect(res.success).toBe(false)
      expect(res.error?.issues.map((i) => i.message)).toContain(rule.message)
    }
    expect(passwordSchema.safeParse('Passw0rd!OK').success).toBe(true)
    expect(passwordSchema.safeParse('P4ssword with spaces_').success).toBe(true)
    expect(passwordSchema.safeParse(`Aa1!${'x'.repeat(130)}`).success).toBe(false)
  })
})

describe('sign-up password field', () => {
  const items = () => within(screen.getByRole('list', { name: 'Password requirements' })).getAllByRole('listitem')

  it('ticks off each requirement as you type, with a strength level', async () => {
    renderApp('/register')
    const user = userEvent.setup()
    const field = await screen.findByLabelText('Password')
    expect(items()).toHaveLength(5)
    expect(items().every((li) => /not met yet/.test(li.textContent ?? ''))).toBe(true)

    await user.type(field, 'abcdefgh')
    expect(screen.getByText('At least 8 characters').closest('li')).toHaveTextContent('(met)')
    expect(screen.getByText('One lowercase letter (a-z)').closest('li')).toHaveTextContent('(met)')
    expect(screen.getByText('One special character (! @ # $ …)').closest('li')).toHaveTextContent('not met yet')
    expect(screen.getByText('Weak')).toBeInTheDocument()

    await user.type(field, 'A1')
    expect(screen.getByText('Good')).toBeInTheDocument()
    await user.type(field, '!')
    expect(screen.getByText('Strong')).toBeInTheDocument()
    expect(items().every((li) => /\(met\)/.test(li.textContent ?? ''))).toBe(true)
    expect(screen.getByText('5 of 5 requirements met')).toBeInTheDocument()
  })

  it('shows and hides what was typed', async () => {
    renderApp('/register')
    const user = userEvent.setup()
    const field = await screen.findByLabelText('Password')
    expect(field).toHaveAttribute('type', 'password')
    await user.click(screen.getAllByRole('button', { name: 'Show characters' })[0]!)
    expect(field).toHaveAttribute('type', 'text')
    expect(screen.getByRole('button', { name: 'Hide characters' })).toHaveAttribute('aria-pressed', 'true')
    await user.click(screen.getByRole('button', { name: 'Hide characters' }))
    expect(field).toHaveAttribute('type', 'password')
  })

  it('refuses a password with no special character and says which rule is missing', async () => {
    renderApp('/register')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('First name'), 'Ann')
    await user.type(screen.getByLabelText('Last name'), 'Lee')
    await user.type(screen.getByLabelText('Email'), 'ann@example.com')
    await user.type(screen.getByLabelText('Password'), 'Passw0rdOK')
    await user.type(screen.getByLabelText('Confirm password'), 'Passw0rdOK')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByText('Include a special character')).toBeInTheDocument()
  })
})
