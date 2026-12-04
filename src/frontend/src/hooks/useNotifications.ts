import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { createOrchestratorConnection, startHubConnection } from '../lib/signalr'
import type { NotificationsSummaryDto } from '../types/api'

export const notificationsKey = ['notifications'] as const

/**
 * Notificacoes do sino do usuario autenticado + total de nao lidas (badge). O
 * escopo por usuario e derivado do token no backend. Polling de 60s serve de
 * fallback quando o SignalR (useNotificationsRealtime) esta indisponivel.
 */
export function useNotifications() {
  return useQuery({
    queryKey: notificationsKey,
    queryFn: async () => {
      const res = await api.get<NotificationsSummaryDto>('/api/notifications', {
        params: { page: 1, pageSize: 20 },
      })
      return res.data
    },
    refetchInterval: 60_000,
  })
}

/** Marca UMA notificacao como lida e revalida o sino. */
export function useMarkNotificationRead() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/api/notifications/${id}/read`)
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: notificationsKey }),
  })
}

/** Marca TODAS as nao lidas como lidas e revalida o sino. */
export function useMarkAllNotificationsRead() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      await api.post('/api/notifications/read-all')
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: notificationsKey }),
  })
}

/**
 * Inscreve no OrchestratorHub e revalida o sino ao receber "NotificationReceived"
 * (push direcionado ao destinatario via Clients.User no backend). Sem push, o
 * polling de 60s do useNotifications mantem o sino atualizado.
 */
export function useNotificationsRealtime() {
  const qc = useQueryClient()
  useEffect(() => {
    const connection = createOrchestratorConnection()
    const onReceived = () => {
      qc.invalidateQueries({ queryKey: notificationsKey })
    }
    connection.on('NotificationReceived', onReceived)
    const stop = startHubConnection(connection)
    return () => {
      connection.off('NotificationReceived', onReceived)
      stop()
    }
  }, [qc])
}
