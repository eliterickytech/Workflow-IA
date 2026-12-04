import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { ProjectDto } from '../types/api'

// Backend: GET/POST/PUT/DELETE /api/projects (PeopleBudget.Orchestrator.API.ProjectsController).
// O DELETE e logico (Deactivate). Nao ha endpoint para reativar — IsActive so muda no Create.

export interface CreateProjectPayload {
  name: string
  slug: string
  description: string
  /** RIC-281: rastreador do projeto (nome do enum). Nulo = nao declarado. */
  tracker?: string | null
  /** RIC-281: provedor de repositorio do projeto (nome do enum). */
  repository?: string | null
}

export interface UpdateProjectPayload {
  name: string
  description: string
  /** Nulo preserva o atual; texto vazio limpa. */
  tracker?: string | null
  repository?: string | null
}

/** Todos os projetos (ativos e inativos). Diferente de useMyProjects, que so
 *  traz os projetos aos quais o usuario logado tem acesso. */
export function useProjects(enabled = true) {
  return useQuery({
    queryKey: ['projects'],
    queryFn: async () => (await api.get<ProjectDto[]>('/api/projects')).data,
    staleTime: 30_000,
    enabled,
  })
}

function invalidate(qc: ReturnType<typeof useQueryClient>) {
  qc.invalidateQueries({ queryKey: ['projects'] })
  qc.invalidateQueries({ queryKey: ['me', 'projects'] })
}

export function useCreateProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateProjectPayload) => (await api.post<ProjectDto>('/api/projects', p)).data,
    onSuccess: () => invalidate(qc),
  })
}

export function useUpdateProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateProjectPayload }) =>
      (await api.put<ProjectDto>(`/api/projects/${id}`, payload)).data,
    onSuccess: () => invalidate(qc),
  })
}

export function useDeleteProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/projects/${id}`) },
    onSuccess: () => invalidate(qc),
  })
}
