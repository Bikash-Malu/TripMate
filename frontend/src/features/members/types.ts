import type { TripMember } from '@/features/trips/types'

export type MemberRole = 'TripManager' | 'NormalUser'
export const ROLE_LABEL: Record<MemberRole, string> = { TripManager: 'Manager', NormalUser: 'Member' }

export interface TripInvitation {
  id: string
  email: string
  role: MemberRole
  invitedByName: string
  sentAtUtc: string
  expiresAtUtc: string
  isExpired: boolean
}

export interface TripMembers {
  members: TripMember[]
  invitations: TripInvitation[]
  canManage: boolean
  maxMembers: number
}

export interface InvitationPreview {
  tripName: string
  destination: string
  startDate: string
  endDate: string
  invitedByName: string
  role: MemberRole
  email: string
  /** Pending, Expired, Accepted, Rejected or Cancelled. */
  state: string
  matchesYourAccount: boolean
  alreadyMember: boolean
}
