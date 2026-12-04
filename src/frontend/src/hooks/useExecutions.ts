import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { ExecutionDto, ExecutionSummaryDto, PagedResult } from '../types/api'

export interface ExecutionFilters {
  status?: string
  workflow?: string
  issue?: string
  activityId?: string
  from?: string
  to?: string
  page?: number
  pageSize?: number
}

export function useExecutions(filters: ExecutionFilters) {
  return useQuery({
    queryKey: ['executions', 'list', filters],
    queryFn: async () => {
      const res = await api.get<PagedResult<ExecutionSummaryDto>>('/api/executions', { params: filters })
      return res.data
    },
    refetchInterval: 15_000,
    placeholderData: (prev) => prev,
  })
}

export function useSetStepRunSubProject(executionId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ stepRunId, subProjectName }: { stepRunId: string; subProjectName: string | null }) => {
      const res = await api.patch<ExecutionDto>(
        `/api/executions/${executionId}/steps/${stepRunId}/sub-project`,
        { subProjectName },
      )
      return res.data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['executions', 'detail', executionId] })
      qc.invalidateQueries({ queryKey: ['executions'] })
    },
  })
}

export function useExecution(id: string | null, options?: { refetchIntervalMs?: number }) {
  return useQuery({
    queryKey: ['executions', 'detail', id],
    queryFn: async () => {
      const res = await api.get<ExecutionDto>(`/api/executions/${id}`)
      return res.data
    },
    enabled: !!id,
    refetchInterval: (q) => {
      // Para de pollar se a execucao nao existe mais (404). Activity tem o
      // pointer pra lastExecutionId quebrado — UI exibe "atividade sem execucao".
      const err = q.state.error as { response?: { status?: number } } | undefined
      if (err?.response?.status === 404) return false
      // Nao ha o que pollar depois de um estado terminal (RIC-132, F-04): o
      // dado nao muda mais, entao paramos mesmo com refetchIntervalMs setado.
      const status = q.state.data?.status
      if (status === 'Completed' || status === 'Failed' || status === 'Cancelled' || status === 'Rejected')
        return false
      return options?.refetchIntervalMs ?? false
    },
    retry: (failureCount, error) => {
      const err = error as { response?: { status?: number } }
      if (err?.response?.status === 404) return false
      return failureCount < 2
    },
  })
}

/**
 * POST /api/executions/{id}/approve-step. Aprovado=true transita pra Running
 * + ResumeAsync (workflow segue do ultimo step). Aprovado=false rejeita
 * (feedback obrigatorio). Invalida o cache de detail pra reflitir o novo
 * status imediatamente.
 */
export function useApproveExecutionStep(executionId: string | null) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ approved, stepOrder, feedback }: {
      approved: boolean
      stepOrder?: number
      feedback?: string
    }) => {
      const res = await api.post<ExecutionDto>(
        `/api/executions/${executionId}/approve-step`,
        { approved, stepOrder: stepOrder ?? null, feedback: feedback ?? null },
      )
      return res.data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['executions', 'detail', executionId] })
      qc.invalidateQueries({ queryKey: ['executions'] })
      qc.invalidateQueries({ queryKey: ['activities'] })
    },
  })
}
