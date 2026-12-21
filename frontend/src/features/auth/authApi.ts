import { apiClient, unwrap } from '@/services/apiClient'
import type { AuthResponse, User } from './types'

export interface RegisterInput { email: string; password: string; firstName: string; lastName: string }
export interface UpdateProfileInput {
  firstName: string; lastName: string; phoneNumber: string | null
  bio: string | null; homeCity: string | null; preferredCurrency: string
}

export const authApi = {
  register: (input: RegisterInput) => unwrap<AuthResponse>(apiClient.post('/auth/register', input)),
  login: (input: { email: string; password: string }) => unwrap<AuthResponse>(apiClient.post('/auth/login', input)),
  logout: () => apiClient.post('/auth/logout'),
  forgotPassword: (email: string) => unwrap<{ message: string }>(apiClient.post('/auth/forgot-password', { email })),
  resetPassword: (input: { email: string; token: string; newPassword: string }) =>
    unwrap<{ message: string }>(apiClient.post('/auth/reset-password', input)),
  uploadPhoto: (file: File) => {
    const form = new FormData()
    form.append('file', file)
    return unwrap<User>(apiClient.put('/profile/photo', form, { headers: { 'Content-Type': 'multipart/form-data' } }))
  },
  removePhoto: () => unwrap<User>(apiClient.delete('/profile/photo')),
  /** The photo needs the bearer token, so it is fetched with the API client and shown from memory. */
  photo: async (): Promise<Blob> => (await apiClient.get<Blob>('/profile/photo', { responseType: 'blob' })).data,
  updateProfile: (input: UpdateProfileInput) => unwrap<User>(apiClient.put('/auth/me', input)),
}
