import { useEffect } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { createOrchestratorConnection, startHubConnection } from '../lib/signalr'
import type { ExecutionSummaryDto } from '../types/api'

/**
 * Conecta ao OrchestratorHub e mantem o cache da ActivityLivePage atualizado
 * em tempo real para UMA atividade. Filtra eventos pelo activityId — eventos
 * de outras atividades sao ignorados. Reusa o filtro de GatePending/GateDecided
 * via useGateRealtime ja instalado dentro do GateTimelinePanel.
 *
 * Invalidacoes ao receber ExecutionStarted/ExecutionChanged desta atividade:
 *  - useActivity(activityId) -> refletir lastExecutionId/Status novos
 *  - useExecution(summary.id) -> refletir stepRuns recem-adicionados
 *  - useExecutionChecklist(summary.id) -> checklist obrigatorio da execucao
 */
export function useActivityLiveRealtime(activityId: string | null | undefined) {
  const qc = useQueryClient()
  useEffect(() => {
    if (!activityId) return
    const conn = createOrchestratorConnection()

    const onExec = (summary: ExecutionSummaryDto) => {
      if (summary.activityId !== activityId) return
      qc.invalidateQueries({ queryKey: ['activities', 'detail', activityId] })
      if (summary.id) {
        qc.invalidateQueries({ queryKey: ['executions', 'detail', summary.id] })
        qc.invalidateQueries({ queryKey: ['executions', 'checklist', summary.id] })
      }
    }
    conn.on('ExecutionStarted', onExec)
    conn.on('ExecutionChanged', onExec)

    // Falha de start e silenciosa de proposito: a invalidacao por polling cobre.
    return startHubConnection(conn)
  }, [activityId, qc])
}
