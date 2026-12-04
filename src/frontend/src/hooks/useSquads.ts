import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { SquadDto } from '../types/api'

/** projectId: Guid = projeto da equipe; '' = equipe global (so Administrador Global);
 *  ausente = criacao no projeto ativo / edicao preserva o atual. */
export interface CreateSquadPayload {
  name: string
  slug?: string
  description?: string | null
  projectId?: string
}
export interface UpdateSquadPayload {
  name?: string
  description?: string | null
  isActive?: boolean
  projectId?: string
}

export function useSquads(isActive?: boolean) {
  const params: Record<string, string | boolean> = {}
  if (typeof isActive === 'boolean') params.isActive = isActive
  return useQuery({
    queryKey: ['squads', params],
    queryFn: async () => {
      const res = await api.get<SquadDto[]>('/api/squads', { params })
      return res.data
    },
    staleTime: 30_000,
  })
}

export function useCreateSquad() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateSquadPayload) => (await api.post<SquadDto>('/api/squads', p)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['squads'] }) },
  })
}

export function useUpdateSquad() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateSquadPayload }) =>
      (await api.put<SquadDto>(`/api/squads/${id}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['squads'] }) },
  })
}

export function useDeleteSquad() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/squads/${id}`) },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['squads'] }) },
  })
}
