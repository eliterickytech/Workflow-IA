import { useEffect, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { HubConnectionState } from '@microsoft/signalr'
import { createOrchestratorConnection, startHubConnection } from '../lib/signalr'
import { useAuth } from '../lib/auth'
import { dashboardMetricsKey, developmentTimeKey, liveExecutionsKey, periodExecutionsKey, weeklyActivityKey, activityDashboardKey } from './useDashboard'
import type { ExecutionSummaryDto, PagedResult } from '../types/api'

/**
 * Conecta ao OrchestratorHub e mantem o cache do Dashboard atualizado em tempo
 * real. Filtra eventos SignalR pelo dono: admin ve tudo, nao-admin ignora
 * execucoes que nao sao suas (anti-vazamento de dados via WebSocket).
 */
export function useOrchestratorRealtime(): boolean {
  const queryClient = useQueryClient()
  const { user } = useAuth()
  const [connected, setConnected] = useState(false)

  useEffect(() => {
    const connection = createOrchestratorConnection()

    const onExecution = (summary: ExecutionSummaryDto) => {
      // Nao-admin: ignora eventos de execucoes de outros usuarios. O perfil admin
      // vem resolvido do backend no DTO (RIC-186): Administrador ou Global.
      const admin = !!user?.isAdministrator || !!user?.isGlobalAdmin
      if (!admin && summary.ownerUserId && user?.id && summary.ownerUserId !== user.id) return

      // O evento de tempo real nao resolve pessoa (ownerName/ownerSquad chegam nulos):
      // preserva o que a listagem ja trouxe e, se a execucao e nova na tabela, refaz a
      // listagem para buscar quem disparou.
      const cached = queryClient.getQueryData<PagedResult<ExecutionSummaryDto>>(liveExecutionsKey)
      const previous = cached?.items.find((e) => e.id === summary.id)
      const merged: ExecutionSummaryDto = {
        ...summary,
        ownerName: summary.ownerName ?? previous?.ownerName ?? null,
        ownerSquad: summary.ownerSquad ?? previous?.ownerSquad ?? null,
      }
      queryClient.setQueryData<PagedResult<ExecutionSummaryDto>>(liveExecutionsKey, (prev) => {
        if (!prev) return prev
        const others = prev.items.filter((e) => e.id !== summary.id)
        const items = summary.status === 'Running' ? [merged, ...others] : others
        return { ...prev, items, total: items.length }
      })
      if (cached && summary.status === 'Running' && !previous && !merged.ownerName) {
        queryClient.invalidateQueries({ queryKey: liveExecutionsKey })
      }
      queryClient.invalidateQueries({ queryKey: periodExecutionsKey })
      queryClient.invalidateQueries({ queryKey: developmentTimeKey })
      queryClient.invalidateQueries({ queryKey: dashboardMetricsKey })
      queryClient.invalidateQueries({ queryKey: weeklyActivityKey })
      queryClient.invalidateQueries({ queryKey: activityDashboardKey })
    }

    connection.on('ExecutionStarted', onExecution)
    connection.on('ExecutionChanged', onExecution)
    connection.onreconnected(() => setConnected(true))
    connection.onreconnecting(() => setConnected(false))
    connection.onclose(() => setConnected(false))

    const stop = startHubConnection(connection, {
      onStarted: () => setConnected(connection.state === HubConnectionState.Connected),
      onFailed: () => setConnected(false),
    })

    return () => {
      connection.off('ExecutionStarted', onExecution)
      connection.off('ExecutionChanged', onExecution)
      stop()
    }
  }, [queryClient])

  return connected
}
