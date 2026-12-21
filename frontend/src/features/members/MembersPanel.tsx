import { zodResolver } from '@hookform/resolvers/zod'
import { Mail, RefreshCw, UserMinus, UserPlus, X } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { FormField } from '@/components/forms/FormField'
import { SelectField } from '@/components/forms/SelectField'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { formatDate } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import type { TripDetail, TripMember } from '@/features/trips/types'
import { ROLE_LABEL, type MemberRole } from './types'
import { useMemberMutations, useMembers } from './useMembers'

const inviteSchema = z.object({
  email: z.string().trim().min(1, 'Enter an email address').email('Enter a valid email address'),
  role: z.enum(['NormalUser', 'TripManager']),
})
type InviteValues = z.infer<typeof inviteSchema>

/**
 * Members of a trip. Everyone sees who is on it and can leave; managers also invite, change roles, remove people
 * and manage pending invitations. What is shown comes from the server's `canManage`, so the UI never offers a change
 * the API would refuse (for example on a cancelled trip).
 */
export function MembersPanel({ trip }: { trip: TripDetail }) {
  const navigate = useNavigate()
  const toast = useToast()
  const query = useMembers(trip.id)
  const { invite, resend, revoke, changeRole, remove } = useMemberMutations(trip.id)
  const [confirm, setConfirm] = useState<TripMember | null>(null)
  const { register, handleSubmit, reset, formState: { errors } } = useForm<InviteValues>({
    resolver: zodResolver(inviteSchema), defaultValues: { email: '', role: 'NormalUser' },
  })

  // Until the dedicated list arrives, the trip's own member list is shown read-only.
  const members: TripMember[] = query.data?.members ?? trip.members
  const invitations = query.data?.invitations ?? []
  const canManage = query.data?.canManage ?? false
  const full = query.data ? members.length + invitations.filter((i) => !i.isExpired).length >= query.data.maxMembers : false
  const busy = invite.isPending || resend.isPending || revoke.isPending || changeRole.isPending || remove.isPending
  const fail = (e: unknown) => toast.error(toApiError(e).message)

  const onInvite = handleSubmit((v) => invite.mutate(v, {
    onSuccess: () => { toast.success(`Invitation sent to ${v.email}.`); reset({ email: '', role: v.role }) },
    onError: fail,
  }))

  const doRemove = (m: TripMember) => {
    setConfirm(null)
    remove.mutate(m.userId, {
      onSuccess: () => {
        toast.success(m.isYou ? 'You left the trip.' : `${m.name} was removed.`)
        if (m.isYou) void navigate('/trips', { replace: true })
      },
      onError: fail,
    })
  }

  return (
    <Card className="content-start self-start">
      <CardHeader><CardTitle>Members ({members.length})</CardTitle></CardHeader>
      <CardContent className="grid gap-4">
        <ul className="divide-y divide-border text-sm" aria-label="Trip members">
          {members.map((m) => (
            <li key={m.userId} className="flex flex-wrap items-center justify-between gap-2 py-2">
              <span>{m.name}{m.isYou ? <span className="text-muted-foreground"> (you)</span> : null}</span>
              <span className="flex items-center gap-1.5">
                {canManage ? (
                  <select aria-label={`Role for ${m.name}`} value={m.role} disabled={busy}
                    className="h-8 rounded-md border border-border bg-card px-2 text-xs"
                    onChange={(e) => {
                      const role = e.target.value as MemberRole // read now: the controlled select re-renders before the request settles
                      changeRole.mutate({ userId: m.userId, role }, {
                        onSuccess: () => toast.success(`${m.name} is now ${role === 'TripManager' ? 'a manager' : 'a member'}.`), onError: fail,
                      })
                    }}>
                    <option value="NormalUser">{ROLE_LABEL.NormalUser}</option>
                    <option value="TripManager">{ROLE_LABEL.TripManager}</option>
                  </select>
                ) : (
                  <span className="rounded-md bg-muted px-1.5 py-0.5 text-xs text-muted-foreground">{ROLE_LABEL[m.role as MemberRole] ?? m.role}</span>
                )}
                {(canManage || m.isYou) && (
                  <Button variant="ghost" size="sm" disabled={busy} aria-label={m.isYou ? 'Leave trip' : `Remove ${m.name}`} onClick={() => setConfirm(m)}>
                    <UserMinus className="size-4" aria-hidden />{m.isYou ? 'Leave' : null}
                  </Button>
                )}
              </span>
            </li>
          ))}
        </ul>

        {confirm && (
          <div role="alertdialog" aria-label="Confirm removal" className="grid gap-2 rounded-lg border border-border p-3 text-sm">
            <p>{confirm.isYou ? 'Leave this trip? You will lose access unless a manager invites you again.' : `Remove ${confirm.name} from this trip?`}</p>
            <div className="flex gap-2">
              <Button size="sm" variant="destructive" disabled={busy} onClick={() => doRemove(confirm)}>{confirm.isYou ? 'Yes, leave' : 'Yes, remove'}</Button>
              <Button size="sm" variant="ghost" onClick={() => setConfirm(null)}>Cancel</Button>
            </div>
          </div>
        )}

        {query.isError && <p role="alert" className="text-sm text-destructive">Could not load invitations. {toApiError(query.error).message}</p>}

        {canManage && (
          <>
            <form onSubmit={onInvite} noValidate className="grid gap-3 border-t border-border pt-4" aria-label="Invite someone">
              <h3 className="flex items-center gap-2 text-sm font-medium"><UserPlus className="size-4" aria-hidden /> Invite someone</h3>
              <FormField label="Email" type="email" autoComplete="off" error={errors.email?.message} {...register('email')} />
              <SelectField label="Role" {...register('role')}>
                <option value="NormalUser">Member: can view the trip</option>
                <option value="TripManager">Manager: can also change the trip and its members</option>
              </SelectField>
              <Button type="submit" disabled={busy || full}>{invite.isPending ? 'Sending…' : 'Send invitation'}</Button>
              {full && <p className="text-xs text-muted-foreground">This trip has reached its member limit.</p>}
            </form>

            {invitations.length > 0 && (
              <div className="grid gap-2 border-t border-border pt-4">
                <h3 className="text-sm font-medium">Pending invitations ({invitations.length})</h3>
                <ul className="divide-y divide-border text-sm" aria-label="Pending invitations">
                  {invitations.map((i) => (
                    <li key={i.id} className="grid gap-1 py-2">
                      <span className="flex items-center gap-2 break-all"><Mail className="size-4 shrink-0 text-muted-foreground" aria-hidden />{i.email}</span>
                      <span className="text-xs text-muted-foreground">
                        {ROLE_LABEL[i.role]} · invited by {i.invitedByName} · {i.isExpired ? 'expired' : `expires ${formatDate(i.expiresAtUtc)}`}
                      </span>
                      <span className="flex gap-2">
                        <Button size="sm" variant="outline" disabled={busy} aria-label={`Resend invitation to ${i.email}`}
                          onClick={() => resend.mutate(i.id, { onSuccess: () => toast.success(`Invitation re-sent to ${i.email}.`), onError: fail })}>
                          <RefreshCw className="size-3.5" aria-hidden /> Resend
                        </Button>
                        <Button size="sm" variant="ghost" disabled={busy} aria-label={`Withdraw invitation to ${i.email}`}
                          onClick={() => revoke.mutate(i.id, { onSuccess: () => toast.success('Invitation withdrawn.'), onError: fail })}>
                          <X className="size-3.5" aria-hidden /> Withdraw
                        </Button>
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </>
        )}
      </CardContent>
    </Card>
  )
}
