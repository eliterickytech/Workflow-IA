import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { ExecutionChecklistDto } from '../types/api'

/** Intervalo de atualizacao enquanto a execucao esta viva: o agente marca itens pelas tools do MCP e
 *  o gate de entrega marca os fixos, entao a tela relê sozinha. */
export const CHECKLIST_LIVE_REFETCH_MS = 4_000

/**
 * GET /api/executions/{id}/checklist. 204 = execucao sem checklist (sem ISSUE ou anterior a regra):
 * devolve null. Com `live`, relê a cada {@link CHECKLIST_LIVE_REFETCH_MS}; o SignalR da execucao
 * (useActivityLiveRealtime) tambem invalida a chave `['executions', 'checklist', id]`.
 */
export function useExecutionChecklist(executionId: string | null | undefined, live: boolean) {
  return useQuery({
    queryKey: ['executions', 'checklist', executionId],
    queryFn: async () => {
      const res = await api.get<ExecutionChecklistDto | ''>(`/api/executions/${executionId}/checklist`)
      return res.status === 204 || !res.data ? null : res.data
    },
    enabled: !!executionId,
    refetchInterval: live ? CHECKLIST_LIVE_REFETCH_MS : false,
    retry: (failureCount, error) => {
      const status = (error as { response?: { status?: number } }).response?.status
      if (status === 404) return false
      return failureCount < 2
    },
  })
}
