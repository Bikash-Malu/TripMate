import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToast } from '@/components/ui/toast'
import { formatDate } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { Link } from 'react-router-dom'
import { membersApi } from './membersApi'
import { ROLE_LABEL } from './types'

const STATE_TEXT: Record<string, string> = {
  Expired: 'This invitation has expired. Ask the trip manager to send you a new one.',
  Accepted: 'This invitation has already been accepted.',
  Rejected: 'This invitation was declined.',
  Cancelled: 'This invitation was withdrawn by the trip manager.',
}

/** Landing page for the emailed link: /invitations/accept?token=... The account must match the invited address. */
export function AcceptInvitationPage() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const toast = useToast()
  const qc = useQueryClient()
  const preview = useQuery({
    queryKey: ['invitation', token], queryFn: () => membersApi.preview(token), enabled: !!token,
    retry: false,
  })
  const accept = useMutation({
    mutationFn: () => membersApi.accept(token),
    onSuccess: (r) => {
      void qc.invalidateQueries({ queryKey: ['trips'] })
      void qc.invalidateQueries({ queryKey: ['dashboard'] })
      toast.success(`You joined ${r.tripName}.`)
      void navigate(`/trips/${r.tripId}`, { replace: true })
    },
    onError: (e) => toast.error(toApiError(e).message),
  })
  const decline = useMutation({
    mutationFn: () => membersApi.decline(token),
    onSuccess: () => { toast.success('Invitation declined.'); void navigate('/trips', { replace: true }) },
    onError: (e) => toast.error(toApiError(e).message),
  })

  if (!token) return <ErrorState message="This invitation link is incomplete. Open the link from your email again." />
  if (preview.isLoading) return <div role="status" aria-label="Loading invitation"><Skeleton className="h-40" /></div>
  if (preview.isError || !preview.data)
    return <ErrorState message={toApiError(preview.error).code === 'not_found' ? 'This invitation was not found. It may have been replaced by a newer one.' : 'We could not load this invitation.'}
      {...(toApiError(preview.error).code === 'not_found' ? {} : { onRetry: () => void preview.refetch() })} />

  const p = preview.data
  const pending = p.state === 'Pending'
  const busy = accept.isPending || decline.isPending
  return (
    <>
      <PageHeader title="Trip invitation" description={`${p.invitedByName} invited you to join a trip.`} />
      <Card className="max-w-xl">
        <CardContent className="grid gap-4 pt-6 text-sm">
          <div>
            <p className="text-lg font-semibold">{p.tripName}</p>
            <p className="text-muted-foreground">{p.destination} · {formatDate(p.startDate)} – {formatDate(p.endDate)}</p>
          </div>
          <p>You would join as a <strong>{ROLE_LABEL[p.role]}</strong>.</p>
          {!pending && <p role="note">{STATE_TEXT[p.state] ?? 'This invitation can no longer be used.'}</p>}
          {pending && !p.matchesYourAccount && (
            <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-destructive">
              This invitation was sent to {p.email}. Sign in with that account to accept it.
            </p>
          )}
          {pending && p.alreadyMember && <p role="note">You are already a member of this trip.</p>}
          <div className="flex flex-wrap gap-2">
            {pending && p.matchesYourAccount && (
              <>
                <Button disabled={busy} onClick={() => accept.mutate()}>{accept.isPending ? 'Joining…' : 'Accept invitation'}</Button>
                <Button variant="outline" disabled={busy} onClick={() => decline.mutate()}>Decline</Button>
              </>
            )}
            <Link to="/trips" className={buttonVariants({ variant: 'ghost' })}>My trips</Link>
          </div>
        </CardContent>
      </Card>
    </>
  )
}
