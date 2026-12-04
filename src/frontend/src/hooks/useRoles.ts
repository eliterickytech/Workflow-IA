import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { RoleDto } from '../types/api'

// Backend: GET/POST/PUT/DELETE /api/roles (RolesController).
// DELETE e logico (Deactivate); o PUT pode reativar via isActive.

export interface CreateRolePayload {
  name: string
  description?: string | null
  color?: string | null
  icon?: string | null
  /** Code do perfil de RBAC associado (RIC-107); null = sem perfil (piso minimo). */
  profile?: string | null
}

export interface UpdateRolePayload {
  name?: string
  description?: string | null
  color?: string | null
  icon?: string | null
  isActive?: boolean
  /** Sempre aplicado no backend: null LIMPA a associacao de perfil (RIC-107). */
  profile?: string | null
}

export function useRoles(isActive?: boolean) {
  const params: Record<string, boolean> = {}
  if (typeof isActive === 'boolean') params.isActive = isActive
  return useQuery({
    queryKey: ['roles', params],
    queryFn: async () => (await api.get<RoleDto[]>('/api/roles', { params })).data,
    staleTime: 60_000,
  })
}

export function useCreateRole() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateRolePayload) => (await api.post<RoleDto>('/api/roles', p)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['roles'] }) },
  })
}

export function useUpdateRole() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateRolePayload }) =>
      (await api.put<RoleDto>(`/api/roles/${id}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['roles'] }) },
  })
}

export function useDeleteRole() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/roles/${id}`) },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['roles'] }) },
  })
}
