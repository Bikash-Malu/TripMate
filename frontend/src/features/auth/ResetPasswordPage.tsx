import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useSearchParams } from 'react-router-dom'
import { PasswordField } from '@/components/forms/PasswordField'
import { Button } from '@/components/ui/button'
import { authApi } from './authApi'
import { AuthLayout } from './AuthLayout'
import { resetSchema, type ResetValues } from './schemas'
import { useServerError } from './useServerError'

export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const email = params.get('email') ?? ''
  const token = params.get('token') ?? ''
  const [done, setDone] = useState(false)
  const server = useServerError()
  const { register, handleSubmit, watch, formState: { errors, isSubmitting } } =
    useForm<ResetValues>({ resolver: zodResolver(resetSchema) })
  const newPassword = watch('newPassword') ?? ''

  if (!email || !token) {
    return (
      <AuthLayout title="Reset password">
        <p role="alert" className="text-sm">This reset link is incomplete. <Link to="/forgot-password" className="text-primary underline">Request a new one</Link>.</p>
      </AuthLayout>
    )
  }

  const onSubmit = handleSubmit(async ({ newPassword }) => {
    server.clear()
    try {
      await authApi.resetPassword({ email, token, newPassword })
      setDone(true)
    } catch (err) {
      server.capture(err)
    }
  })

  return (
    <AuthLayout title="Choose a new password">
      {done ? (
        <div className="flex flex-col gap-4">
          <p role="status" className="rounded-lg bg-muted p-3 text-sm">Your password has been reset.</p>
          <Link to="/login" className="text-sm text-primary underline">Sign in</Link>
        </div>
      ) : (
        <form onSubmit={onSubmit} noValidate className="flex flex-col gap-4">
          {server.message && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{server.message}</p>}
          <PasswordField label="New password" autoComplete="new-password" checklistFor={newPassword} error={errors.newPassword?.message} {...register('newPassword')} />
          <PasswordField label="Confirm new password" autoComplete="new-password" error={errors.confirmPassword?.message} {...register('confirmPassword')} />
          <Button type="submit" disabled={isSubmitting}>{isSubmitting ? 'Saving…' : 'Reset password'}</Button>
        </form>
      )}
    </AuthLayout>
  )
}
