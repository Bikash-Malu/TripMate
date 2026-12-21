import { apiClient, unwrap } from '@/services/apiClient'
import type { InvitationPreview, MemberRole, TripMembers } from './types'

export const membersApi = {
  list: (tripId: string) => unwrap<TripMembers>(apiClient.get(`/trips/${tripId}/members`)),
  invite: (tripId: string, email: string, role: MemberRole) =>
    unwrap<TripMembers>(apiClient.post(`/trips/${tripId}/invitations`, { email, role })),
  resend: (tripId: string, invitationId: string) =>
    unwrap<TripMembers>(apiClient.post(`/trips/${tripId}/invitations/${invitationId}/resend`)),
  revoke: (tripId: string, invitationId: string) =>
    unwrap<TripMembers>(apiClient.delete(`/trips/${tripId}/invitations/${invitationId}`)),
  changeRole: (tripId: string, userId: string, role: MemberRole) =>
    unwrap<TripMembers>(apiClient.put(`/trips/${tripId}/members/${userId}`, { role })),
  remove: async (tripId: string, userId: string) => { await apiClient.delete(`/trips/${tripId}/members/${userId}`) },

  // The token goes in the body, never the URL.
  preview: (token: string) => unwrap<InvitationPreview>(apiClient.post('/invitations/preview', { token })),
  accept: (token: string) => unwrap<{ tripId: string; tripName: string }>(apiClient.post('/invitations/accept', { token })),
  decline: async (token: string) => { await apiClient.post('/invitations/decline', { token }) },
}
