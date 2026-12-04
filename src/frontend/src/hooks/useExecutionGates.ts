import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { createOrchestratorConnection, startHubConnection } from '../lib/signalr'
import type { ExecutionGateDto } from '../types/api'

/**
 * Lista TODOS os gates de uma atividade, somando todas as execucoes. A timeline
 * agrupa por execucao no componente. Usa o ActivityId denormalizado no gate.
 */
export function useGatesByActivity(activityId: string | null | undefined) {
  return useQuery({
    queryKey: ['activity-gates', activityId],
    queryFn: async () => {
      const res = await api.get<ExecutionGateDto[]>(`/api/activities/${activityId}/gates`)
      return res.data
    },
    enabled: !!activityId,
    refetchInterval: 15_000,
  })
}

/**
 * Decide um gate. Cada gate carrega seu proprio executionId (a atividade pode
 * ter gates de varias execucoes), entao a rota e montada por gate. Invalida o
 * cache de gates da atividade no sucesso.
 */
export function useDecideGate(activityId: string | null | undefined) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ executionId, gateId, verdict, comment, approvedCriterionIds }: {
      executionId: string; gateId: string; verdict: string; comment?: string; approvedCriterionIds?: string[]
    }) => {
      const res = await api.post<ExecutionGateDto>(
        `/api/executions/${executionId}/gates/${gateId}/decide`,
        { verdict, comment: comment ?? null, ...(approvedCriterionIds ? { approvedCriterionIds } : {}) },
      )
      return res.data
    },
    onSuccess: (_, decision) => {
      qc.invalidateQueries({ queryKey: ['activity-gates', activityId] })
      qc.invalidateQueries({ queryKey: ['executions', 'checklist', decision.executionId] })
    },
  })
}

/**
 * Inscreve via SignalR no OrchestratorHub e invalida o cache de gates da
 * atividade quando recebe GatePending/GateDecided de qualquer execucao dela.
 * Atualizacao em tempo real para a timeline sem precisar polling.
 */
export function useGateRealtime(activityId: string | null | undefined) {
  const qc = useQueryClient()
  useEffect(() => {
    if (!activityId) return
    const conn = createOrchestratorConnection()

    const onGateEvent = (gate: ExecutionGateDto) => {
      if (gate.activityId !== activityId) return
      qc.invalidateQueries({ queryKey: ['activity-gates', activityId] })
    }
    conn.on('GatePending', onGateEvent)
    conn.on('GateDecided', onGateEvent)

    // Falha de start e silenciosa: o polling de 15s do useGatesByActivity cobre.
    return startHubConnection(conn)
  }, [activityId, qc])
}

/**
 * Gates de UMA execucao (RIC-116, fluxo A / gate na tela de execucao). Usa o
 * endpoint por execucao (GET /api/executions/{id}/gates), diferente do por
 * atividade. Alimenta o painel de gate da ExecutionDetail.
 */
export function useGatesByExecution(executionId: string | null | undefined) {
  return useQuery({
    queryKey: ['execution-gates', executionId],
    queryFn: async () => {
      const res = await api.get<ExecutionGateDto[]>(`/api/executions/${executionId}/gates`)
      return res.data
    },
    enabled: !!executionId,
    refetchInterval: 10_000,
  })
}

/** Decide um gate no contexto da tela de execucao (invalida o cache por execucao). */
export function useDecideExecutionGate(executionId: string | null | undefined) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ gateId, verdict, comment }: {
      gateId: string; verdict: string; comment?: string
    }) => {
      const res = await api.post<ExecutionGateDto>(
        `/api/executions/${executionId}/gates/${gateId}/decide`,
        { verdict, comment: comment ?? null },
      )
      return res.data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['execution-gates', executionId] })
    },
  })
}

/** Realtime dos gates de UMA execucao (OrchestratorHub GatePending/GateDecided). */
export function useExecutionGateRealtime(executionId: string | null | undefined) {
  const qc = useQueryClient()
  useEffect(() => {
    if (!executionId) return
    const conn = createOrchestratorConnection()

    const onGateEvent = (gate: ExecutionGateDto) => {
      if (gate.executionId !== executionId) return
      qc.invalidateQueries({ queryKey: ['execution-gates', executionId] })
    }
    conn.on('GatePending', onGateEvent)
    conn.on('GateDecided', onGateEvent)

    // Falha de start e silenciosa: o refetchInterval de 10s do useGatesByExecution cobre.
    return startHubConnection(conn)
  }, [executionId, qc])
}
