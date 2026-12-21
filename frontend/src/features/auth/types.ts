export interface User {
  id: string
  email: string
  firstName: string
  lastName: string
  phoneNumber: string | null
  bio: string | null
  homeCity: string | null
  preferredCurrency: string
  /** When the profile photo last changed; null when there is none. */
  photoUpdatedAtUtc: string | null
}

export interface AuthResponse {
  accessToken: string
  expiresAtUtc: string
  user: User
}
