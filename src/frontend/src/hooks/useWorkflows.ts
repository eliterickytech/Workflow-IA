import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  CreateWorkflowPayload,
  SaveWorkflowGraphPayload,
  UpdateWorkflowPayload,
  WorkflowDto,
} from '../types/api'

export const workflowsKey = ['workflows'] as const

/** Catalogo dinamico: todos os workflows salvos (com steps + arestas). */
export function useWorkflows() {
  return useQuery({
    queryKey: [...workflowsKey, 'list'],
    queryFn: async () => {
      const res = await api.get<WorkflowDto[]>('/api/workflows')
      return res.data
    },
    staleTime: 30_000,
  })
}

/** Detalhe de um workflow (grafo completo). */
export function useWorkflow(id: string | null) {
  return useQuery({
    queryKey: [...workflowsKey, 'detail', id],
    queryFn: async () => {
      const res = await api.get<WorkflowDto>(`/api/workflows/${id}`)
      return res.data
    },
    enabled: !!id,
  })
}

export function useCreateWorkflow() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateWorkflowPayload) => {
      const res = await api.post<WorkflowDto>('/api/workflows', payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: workflowsKey }),
  })
}

export function useUpdateWorkflow() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateWorkflowPayload }) => {
      const res = await api.put<WorkflowDto>(`/api/workflows/${id}`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: workflowsKey }),
  })
}

/** Save-graph atomico: substitui steps + arestas de uma vez. */
export function useSaveWorkflowGraph() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: SaveWorkflowGraphPayload }) => {
      const res = await api.put<WorkflowDto>(`/api/workflows/${id}/graph`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: workflowsKey }),
  })
}

export function useDeactivateWorkflow() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const res = await api.delete<WorkflowDto>(`/api/workflows/${id}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: workflowsKey }),
  })
}
