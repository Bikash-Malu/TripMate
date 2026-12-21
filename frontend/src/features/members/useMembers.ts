import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { tripKeys } from '@/features/trips/useTrips'
import { membersApi } from './membersApi'
import type { MemberRole } from './types'

export const memberKeys = { list: (tripId: string) => ['trips', 'members', tripId] as const }

export const useMembers = (tripId: string, enabled = true) =>
  useQuery({
    queryKey: memberKeys.list(tripId),
    queryFn: () => membersApi.list(tripId),
    enabled: enabled && !!tripId,
    retry: (count, err) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2,
  })

/** Membership changes also change the trip page (member list, activity) and the lists/dashboard (member counts). */
export function useMemberMutations(tripId: string) {
  const qc = useQueryClient()
  const refreshTrip = () => {
    void qc.invalidateQueries({ queryKey: tripKeys.detail(tripId) })
    void qc.invalidateQueries({ queryKey: ['trips', 'list'] })
    void qc.invalidateQueries({ queryKey: ['dashboard'] })
  }
  const apply = (members: Awaited<ReturnType<typeof membersApi.list>>) => {
    qc.setQueryData(memberKeys.list(tripId), members)
    refreshTrip()
  }

  const invite = useMutation({ mutationFn: (v: { email: string; role: MemberRole }) => membersApi.invite(tripId, v.email, v.role), onSuccess: apply })
  const resend = useMutation({ mutationFn: (invitationId: string) => membersApi.resend(tripId, invitationId), onSuccess: apply })
  const revoke = useMutation({ mutationFn: (invitationId: string) => membersApi.revoke(tripId, invitationId), onSuccess: apply })
  const changeRole = useMutation({ mutationFn: (v: { userId: string; role: MemberRole }) => membersApi.changeRole(tripId, v.userId, v.role), onSuccess: apply })
  const remove = useMutation({
    mutationFn: (userId: string) => membersApi.remove(tripId, userId),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: memberKeys.list(tripId) }); refreshTrip() },
  })
  return { invite, resend, revoke, changeRole, remove }
}
