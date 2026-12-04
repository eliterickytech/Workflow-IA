import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { SubProjectDto } from '../types/api'

/** Carrega um subprojeto por id (GET /api/subprojects/{id}), com instrucoes/diagramas.
 * Usado pela pagina de Instrucoes & Diagramas (RIC-90). */
export function useSubProject(id?: string) {
  return useQuery({
    queryKey: ['sub-project', id],
    queryFn: async () => (await api.get<SubProjectDto>(`/api/subprojects/${id}`)).data,
    enabled: !!id,
  })
}

// Mutacoes de subprojetos. A LISTAGEM reusa useSubProjects(projectId?) de
// ../hooks/useActivities (queryKey ['sub-projects', ...]); por isso invalidamos
// o prefixo ['sub-projects'] aqui.
//
// Backend: POST/PUT/DELETE /api/subprojects (SubProjectsController). O DELETE e
// logico (Deactivate) e o PUT nao altera ProjectId nem Slug.

export interface CreateSubProjectPayload {
  name: string
  slug: string
  description: string
  projectId: string
  /** FK -> technologies._id. */
  technologyId?: string | null
  repoPath?: string | null
}

export interface UpdateSubProjectPayload {
  name: string
  description: string
  /** FK -> technologies._id. */
  technologyId?: string | null
  repoPath?: string | null
  /** Quando informado, move o subprojeto para outro projeto (reparenting). */
  projectId?: string
}

export function useCreateSubProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateSubProjectPayload) =>
      (await api.post<SubProjectDto>('/api/subprojects', p)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useUpdateSubProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateSubProjectPayload }) =>
      (await api.put<SubProjectDto>(`/api/subprojects/${id}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

/**
 * Elege o subprojeto PADRAO do projeto (RIC-218/222). A invariante — exatamente um
 * padrao entre os ativos — e garantida no backend; aqui basta invalidar a lista para
 * a marcacao anterior sair da tela.
 */
export function useSetDefaultSubProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) =>
      (await api.put<SubProjectDto>(`/api/subprojects/${id}/default`, {})).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useDeleteSubProject() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/subprojects/${id}`) },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

// ── Instrucoes e diagramas do subprojeto (RIC-83) ──────────────────────────
// Todas as mutacoes retornam o SubProjectDto atualizado e invalidam
// ['sub-projects']. Endpoints em SubProjectsController: {POST,PUT,DELETE,PATCH}
// /api/subprojects/{id}/{instructions|diagrams}[/{itemId}|/reorder].

export interface SubProjectInstructionPayload {
  category: string
  title: string
  content: string
  order: number
}

export interface SubProjectDiagramPayload {
  name: string
  content: string
  format: string
}

export function useAddSubProjectInstruction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: SubProjectInstructionPayload }) =>
      (await api.post<SubProjectDto>(`/api/subprojects/${id}/instructions`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useUpdateSubProjectInstruction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, instructionId, payload }: { id: string; instructionId: string; payload: SubProjectInstructionPayload }) =>
      (await api.put<SubProjectDto>(`/api/subprojects/${id}/instructions/${instructionId}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useRemoveSubProjectInstruction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, instructionId }: { id: string; instructionId: string }) =>
      (await api.delete<SubProjectDto>(`/api/subprojects/${id}/instructions/${instructionId}`)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useReorderSubProjectInstructions() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, orderedIds }: { id: string; orderedIds: string[] }) =>
      (await api.patch<SubProjectDto>(`/api/subprojects/${id}/instructions/reorder`, { orderedIds })).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useAddSubProjectDiagram() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: SubProjectDiagramPayload }) =>
      (await api.post<SubProjectDto>(`/api/subprojects/${id}/diagrams`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useUpdateSubProjectDiagram() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, diagramId, payload }: { id: string; diagramId: string; payload: SubProjectDiagramPayload }) =>
      (await api.put<SubProjectDto>(`/api/subprojects/${id}/diagrams/${diagramId}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}

export function useRemoveSubProjectDiagram() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, diagramId }: { id: string; diagramId: string }) =>
      (await api.delete<SubProjectDto>(`/api/subprojects/${id}/diagrams/${diagramId}`)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['sub-projects'] }) },
  })
}
