import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'

export interface ExecutionProgressRun {
  runId: string
  executionId: string
  stepOrder: number
  agentName: string
  startedAt: string
  updatedAt: string
  endedAt: string | null
  status: string
  phase: string
  cliStartedAt: string | null
  firstOutputAt: string | null
  firstResponseAt?: string | null
  activeAgentName?: string | null
  omittedPhases?: number
  lastOutputAt: string | null
  toolCalls: number
  currentAction: string | null
  sequence?: number
  cli?: { tool: string; engine: string; requestedModel?: string | null; channel: string; executor: string; externalSessionId?: string | null; credits?: number | null } | null
  phases: Array<{ name: string; startedAt: string; endedAt: string | null }>
}

/** Cursor por tentativa: uma resposta atrasada nao regride nem duplica o historico. */
export function mergeExecutionProgress(previous: ExecutionProgressRun[] | undefined, incoming: ExecutionProgressRun[]): ExecutionProgressRun[] {
  const runs = new Map((previous ?? []).map(run => [run.runId, run]))
  for (const run of incoming) {
    const known = runs.get(run.runId)
    const newer = !known || ((run.sequence ?? 0) > 0
      ? (known.sequence ?? 0) <= 0 || run.sequence! > known.sequence!
      : (known.sequence ?? 0) <= 0 && Date.parse(run.updatedAt) > Date.parse(known.updatedAt))
    if (newer) runs.set(run.runId, run)
  }
  return [...runs.values()].sort((a, b) => Date.parse(a.startedAt) - Date.parse(b.startedAt) || a.runId.localeCompare(b.runId))
}

export function useExecutionProgress(id: string, live: boolean) {
  return useQuery({
    // A transicao para encerrado consulta uma ultima vez.
    queryKey: ['executions', 'progress', id, live],
    queryFn: async () => (await api.get<ExecutionProgressRun[]>(`/api/executions/${id}/progress`)).data,
    structuralSharing: (previous, incoming) => mergeExecutionProgress(previous as ExecutionProgressRun[] | undefined, incoming as ExecutionProgressRun[]),
    refetchInterval: live ? 2_000 : false,
    retry: 1,
  })
}
