import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { FormField } from '@/components/forms/FormField'
import { Button } from '@/components/ui/button'
import { useAuth } from './AuthProvider'
import { AuthLayout } from './AuthLayout'
import { loginSchema, type LoginValues } from './schemas'
import { useServerError } from './useServerError'

export function LoginPage() {
  const { login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const server = useServerError()
  const { register, handleSubmit, formState: { errors, isSubmitting } } =
    useForm<LoginValues>({ resolver: zodResolver(loginSchema) })

  const from = (location.state as { from?: string } | null)?.from ?? '/dashboard'

  const onSubmit = handleSubmit(async (values) => {
    server.clear()
    try {
      await login(values.email, values.password)
      void navigate(from, { replace: true })
    } catch (err) {
      server.capture(err)
    }
  })

  return (
    <AuthLayout title="Welcome back" subtitle="Sign in to plan your next trip.">
      <form onSubmit={onSubmit} noValidate className="flex flex-col gap-4">
        {server.message && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{server.message}</p>}
        <FormField label="Email" type="email" autoComplete="email" error={errors.email?.message} {...register('email')} />
        <FormField label="Password" type="password" autoComplete="current-password" error={errors.password?.message} {...register('password')} />
        <Button type="submit" disabled={isSubmitting}>{isSubmitting ? 'Signing in…' : 'Sign in'}</Button>
        <div className="flex justify-between text-sm">
          <Link to="/forgot-password" className="text-primary underline">Forgot password?</Link>
          <Link to="/register" state={location.state} className="text-primary underline">Create account</Link>
        </div>
      </form>
    </AuthLayout>
  )
}
