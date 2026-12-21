import { apiClient, unwrap } from '@/services/apiClient'
import type { Documents } from './types'

export const documentsApi = {
  list: (t: string) => unwrap<Documents>(apiClient.get(`/trips/${t}/documents`)),
  upload: (t: string, file: File, category: string) => {
    const form = new FormData()
    form.append('file', file)
    form.append('category', category)
    return unwrap<Documents>(apiClient.post(`/trips/${t}/documents`, form, { headers: { 'Content-Type': 'multipart/form-data' } }))
  },
  remove: (t: string, id: string) => unwrap<Documents>(apiClient.delete(`/trips/${t}/documents/${id}`)),
  /** Files need the bearer token, so they are fetched with the API client and saved from memory rather than linked to. */
  download: async (t: string, id: string): Promise<Blob> =>
    (await apiClient.get<Blob>(`/trips/${t}/documents/${id}/download`, { responseType: 'blob' })).data,
}
