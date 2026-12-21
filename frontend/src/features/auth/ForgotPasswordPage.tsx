import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router-dom'
import { FormField } from '@/components/forms/FormField'
import { Button } from '@/components/ui/button'
import { authApi } from './authApi'
import { AuthLayout } from './AuthLayout'
import { forgotSchema, type ForgotValues } from './schemas'
import { useServerError } from './useServerError'

export function ForgotPasswordPage() {
  const [sent, setSent] = useState<string | null>(null)
  const server = useServerError()
  const { register, handleSubmit, formState: { errors, isSubmitting } } =
    useForm<ForgotValues>({ resolver: zodResolver(forgotSchema) })

  const onSubmit = handleSubmit(async ({ email }) => {
    server.clear()
    try {
      setSent((await authApi.forgotPassword(email)).message)
    } catch (err) {
      server.capture(err)
    }
  })

  return (
    <AuthLayout title="Forgot password" subtitle="We will email you a reset link.">
      {sent ? (
        <div className="flex flex-col gap-4">
          <p role="status" className="rounded-lg bg-muted p-3 text-sm">{sent}</p>
          <Link to="/login" className="text-sm text-primary underline">Back to sign in</Link>
        </div>
      ) : (
        <form onSubmit={onSubmit} noValidate className="flex flex-col gap-4">
          {server.message && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{server.message}</p>}
          <FormField label="Email" type="email" autoComplete="email" error={errors.email?.message} {...register('email')} />
          <Button type="submit" disabled={isSubmitting}>{isSubmitting ? 'Sending…' : 'Send reset link'}</Button>
          <Link to="/login" className="text-center text-sm text-primary underline">Back to sign in</Link>
        </form>
      )}
    </AuthLayout>
  )
}
