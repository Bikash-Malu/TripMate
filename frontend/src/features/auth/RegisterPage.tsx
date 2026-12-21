import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { FormField } from '@/components/forms/FormField'
import { PasswordField } from '@/components/forms/PasswordField'
import { Button } from '@/components/ui/button'
import { useAuth } from './AuthProvider'
import { AuthLayout } from './AuthLayout'
import { registerSchema, type RegisterValues } from './schemas'
import { useServerError } from './useServerError'

export function RegisterPage() {
  const { register: signUp } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from
  const server = useServerError()
  const { register, handleSubmit, watch, formState: { errors, isSubmitting } } =
    useForm<RegisterValues>({ resolver: zodResolver(registerSchema) })
  const password = watch('password') ?? ''

  const onSubmit = handleSubmit(async ({ confirmPassword: _confirm, ...input }) => {
    server.clear()
    try {
      await signUp(input)
      void navigate(from ?? '/dashboard', { replace: true })
    } catch (err) {
      server.capture(err)
    }
  })

  return (
    <AuthLayout title="Create your account" subtitle="Start planning trips with AI.">
      <form onSubmit={onSubmit} noValidate className="flex flex-col gap-4">
        {server.message && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{server.message}</p>}
        <div className="grid grid-cols-2 gap-3">
          <FormField label="First name" autoComplete="given-name" error={errors.firstName?.message} {...register('firstName')} />
          <FormField label="Last name" autoComplete="family-name" error={errors.lastName?.message} {...register('lastName')} />
        </div>
        <FormField label="Email" type="email" autoComplete="email" error={errors.email?.message} {...register('email')} />
        <PasswordField label="Password" autoComplete="new-password" checklistFor={password} error={errors.password?.message} {...register('password')} />
        <PasswordField label="Confirm password" autoComplete="new-password" error={errors.confirmPassword?.message} {...register('confirmPassword')} />
        <Button type="submit" disabled={isSubmitting}>{isSubmitting ? 'Creating account…' : 'Create account'}</Button>
        <p className="text-center text-sm">Already registered? <Link to="/login" state={location.state} className="text-primary underline">Sign in</Link></p>
      </form>
    </AuthLayout>
  )
}
