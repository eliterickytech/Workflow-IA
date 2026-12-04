import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { PagedResult, UserDto } from '../types/api'

export interface UserFilters {
  /** Filtro por funcao: id do role (catalogo roles). */
  role?: string
  isActive?: boolean
  search?: string
  page?: number
  pageSize?: number
}

export interface CreateUserPayload {
  email: string
  displayName: string
  roleIds?: string[]
  squadIds?: string[]
}

export interface UpdateUserPayload {
  displayName?: string | null
  isActive?: boolean | null
  /** Funcoes (ids). Omitir = sem alteracao. */
  roleIds?: string[]
  /** Equipes (ids). Omitir = sem alteracao. */
  squadIds?: string[]
  /** Pendente de liberacao. Omitir = sem alteracao. Mudar de true -> false
   * (liberar o acesso) dispara o e-mail "defina sua senha". */
  isPendingRelease?: boolean | null
  /** LLMs liberadas ao usuario (admin, RIC-149). Omitir = sem alteracao; a lista
   * substitui o conjunto atual (refs token-less). */
  llmProviderIds?: string[]
  /** LLM default do usuario. Obrigatoria quando ha >=1 LLM liberada. */
  defaultLlmProviderId?: string | null
}

export function useUsers(filters: UserFilters = {}) {
  const params: Record<string, string | number | boolean> = {
    page: filters.page ?? 1,
    pageSize: filters.pageSize ?? 20,
  }
  if (filters.role) params.role = filters.role
  if (typeof filters.isActive === 'boolean') params.isActive = filters.isActive
  if (filters.search) params.search = filters.search

  return useQuery({
    queryKey: ['users', params],
    queryFn: async () => {
      const res = await api.get<PagedResult<UserDto>>('/api/users', { params })
      return res.data
    },
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  })
}

export function useUser(id: string | undefined) {
  return useQuery({
    queryKey: ['users', 'detail', id],
    queryFn: async () => {
      const res = await api.get<UserDto>(`/api/users/${id}`)
      return res.data
    },
    enabled: !!id,
  })
}

export function useCreateUser() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateUserPayload) => {
      const res = await api.post<UserDto>('/api/users', payload)
      return res.data
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['users'] }) },
  })
}

export function useUpdateUser() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateUserPayload }) => {
      const res = await api.put<UserDto>(`/api/users/${id}`, payload)
      return res.data
    },
    onSuccess: (_data, vars) => {
      qc.invalidateQueries({ queryKey: ['users'] })
      qc.invalidateQueries({ queryKey: ['users', 'detail', vars.id] })
    },
  })
}

export function useDeleteUser() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/api/users/${id}`)
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['users'] }) },
  })
}

export function useAdminResetPassword() {
  return useMutation({
    mutationFn: async ({ id, newPassword }: { id: string; newPassword: string }) => {
      await api.post(`/api/users/${id}/password/admin-reset`, { newPassword })
    },
  })
}

/** Troca da PROPRIA senha (self-service, exige a senha atual). Qualquer usuario
 * autenticado pode chamar para o proprio id — nunca para outro. */
export function useChangeMyPassword() {
  return useMutation({
    mutationFn: async ({ id, currentPassword, newPassword }: { id: string; currentPassword: string; newPassword: string }) => {
      await api.put(`/api/users/${id}/password`, { currentPassword, newPassword })
    },
  })
}

export function useUnlockUser() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/api/users/${id}/unlock`)
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['users'] }) },
  })
}
