import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toApiError } from '@/services/apiClient'
import { documentsApi } from './documentsApi'
import type { Documents } from './types'

export const documentKeys = { list: (t: string) => ['trips', 'documents', t] as const }
const noRetryWhenGone = (count: number, err: unknown) => !['not_found', 'forbidden'].includes(toApiError(err).code) && count < 2

export const useDocuments = (t: string) =>
  useQuery({ queryKey: documentKeys.list(t), queryFn: () => documentsApi.list(t), enabled: !!t, retry: noRetryWhenGone })

export function useDocumentMutations(t: string) {
  const qc = useQueryClient()
  const apply = (d: Documents) => { qc.setQueryData(documentKeys.list(t), d) }
  const upload = useMutation({ mutationFn: (v: { file: File; category: string }) => documentsApi.upload(t, v.file, v.category), onSuccess: apply })
  const remove = useMutation({ mutationFn: (id: string) => documentsApi.remove(t, id), onSuccess: apply })
  return { upload, remove }
}
