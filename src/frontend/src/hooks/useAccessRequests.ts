import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

// Backend: PeopleBudget.Orchestrator.API.Controllers.AreasController /
// AccessRequestsController (RIC-78 multi-area).

/** Contexto publico de uma Area resolvida pelo slug (GET /api/areas/{slug}). */
export interface AreaContext {
  id: string
  name: string
  slug: string
  description: string
}

export interface CreateAccessRequestPayload {
  slug: string
  email: string
  displayName: string
  justification?: string
}

export interface AccessRequestResult {
  id: string
  email: string
  displayName: string
  status: string
}

/** Item da fila de aprovacao (visao do admin da area). */
export interface AccessRequestItem {
  id: string
  userId?: string | null
  email: string
  displayName: string
  areaId: string
  areaName?: string | null
  justification?: string | null
  status: string
  decidedBy?: string | null
  decidedAt?: string | null
  decisionReason?: string | null
  createdAt: string
}

/** Resolve a area publica pelo slug. 404 -> slug invalido ou area inativa
 *  (anti-enumeracao: o backend nao revela quais areas existem). */
export function useResolveArea(slug: string | undefined) {
  return useQuery({
    queryKey: ['area', slug],
    queryFn: async () => (await api.get<AreaContext>(`/api/areas/${slug}`)).data,
    enabled: !!slug,
    retry: false,
    staleTime: 60_000,
  })
}

/** Solicitacao de acesso escopada pela area (POST /api/access-requests). */
export function useCreateAccessRequest() {
  return useMutation({
    mutationFn: async (payload: CreateAccessRequestPayload) =>
      (await api.post<AccessRequestResult>('/api/access-requests', payload)).data,
  })
}

/** Fila de solicitacoes (isolada por area no backend via ICurrentUserService). */
export function useAccessRequestQueue(status = 'pending') {
  return useQuery({
    queryKey: ['access-requests', status],
    queryFn: async () =>
      (await api.get<AccessRequestItem[]>(`/api/access-requests?status=${status}`)).data,
    staleTime: 10_000,
  })
}

export function useApproveAccessRequest() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) =>
      (await api.post<AccessRequestItem>(`/api/access-requests/${id}/approve`)).data,
    onSuccess: () => qc.invalidateQueries({ queryKey: ['access-requests'] }),
  })
}

export function useRejectAccessRequest() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason?: string }) =>
      (await api.post<AccessRequestItem>(`/api/access-requests/${id}/reject`, { reason })).data,
    onSuccess: () => qc.invalidateQueries({ queryKey: ['access-requests'] }),
  })
}
