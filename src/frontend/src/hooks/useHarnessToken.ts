import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

/** Situacao do token do harness no projeto do login (RIC-277). Nunca traz o token. */
export interface HarnessTokenStatus {
  projectId: string
  email: string
  hasToken: boolean
  issuedAt?: string | null
}

const KEY = ['harness-token']
const PATH = '/api/users/me/harness-token'

export function useHarnessTokenStatus() {
  return useQuery({
    queryKey: KEY,
    queryFn: async () => (await api.get<HarnessTokenStatus>(PATH)).data,
    retry: false,
  })
}

export function useGenerateHarnessToken() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () => (await api.post<HarnessTokenStatus>(PATH)).data,
    onSuccess: (data) => qc.setQueryData(KEY, data),
  })
}

export function useRevokeHarnessToken() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () => (await api.delete<HarnessTokenStatus>(PATH)).data,
    onSuccess: (data) => qc.setQueryData(KEY, data),
  })
}
