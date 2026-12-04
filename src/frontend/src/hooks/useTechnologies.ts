import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { TechnologyDto } from '../types/api'

// Backend: GET/POST/PUT/DELETE /api/technologies (TechnologiesController).
// DELETE e logico (Deactivate); o PUT pode reativar via isActive.

export interface CreateTechnologyPayload {
  name: string
  description?: string | null
  color?: string | null
  icon?: string | null
}

export interface UpdateTechnologyPayload {
  name?: string
  description?: string | null
  color?: string | null
  icon?: string | null
  isActive?: boolean
}

export function useTechnologies(isActive?: boolean) {
  const params: Record<string, boolean> = {}
  if (typeof isActive === 'boolean') params.isActive = isActive
  return useQuery({
    queryKey: ['technologies', params],
    queryFn: async () => (await api.get<TechnologyDto[]>('/api/technologies', { params })).data,
    staleTime: 60_000,
  })
}

export function useCreateTechnology() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateTechnologyPayload) => (await api.post<TechnologyDto>('/api/technologies', p)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['technologies'] }) },
  })
}

export function useUpdateTechnology() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateTechnologyPayload }) =>
      (await api.put<TechnologyDto>(`/api/technologies/${id}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['technologies'] }) },
  })
}

export function useDeleteTechnology() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/technologies/${id}`) },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['technologies'] }) },
  })
}
