import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  ActivityDashboardDto,
  DashboardExecutionDetailDto,
  DashboardMetricsDto,
  DevelopmentTimeDto,
  ExecutionSummaryDto,
  PagedResult,
  TeamDashboardDto,
  WeeklyActivityDto,
} from '../types/api'

export const dashboardMetricsKey = ['dashboard-metrics'] as const
export const teamDashboardKey = ['dashboard-team'] as const
export const weeklyActivityKey = ['dashboard-weekly-activity'] as const
export const activityDashboardKey = ['dashboard-activities'] as const
export const liveExecutionsKey = ['executions', 'Running'] as const
export const developmentTimeKey = ['dashboard-development-time'] as const
export const dashboardExecutionDetailKey = ['dashboard-execution-detail'] as const

export function useDashboardMetrics(range?: { from?: string; to?: string }) {
  const from = range?.from ?? null
  const to = range?.to ?? null
  return useQuery({
    queryKey: [...dashboardMetricsKey, from, to],
    queryFn: async () => {
      const res = await api.get<DashboardMetricsDto>('/api/dashboard/metrics', {
        params: { from: from ?? undefined, to: to ?? undefined },
      })
      return res.data
    },
    refetchInterval: 30_000,
  })
}

export function useTeamDashboard(range?: { from?: string; to?: string }) {
  const from = range?.from ?? null
  const to = range?.to ?? null
  return useQuery({
    queryKey: [...teamDashboardKey, from, to],
    queryFn: async () => {
      const res = await api.get<TeamDashboardDto>('/api/dashboard/team', {
        params: { from: from ?? undefined, to: to ?? undefined },
      })
      return res.data
    },
    refetchInterval: 30_000,
  })
}

export function useWeeklyActivity() {
  return useQuery({
    queryKey: weeklyActivityKey,
    queryFn: async () => {
      const res = await api.get<WeeklyActivityDto>('/api/dashboard/weekly-activity')
      return res.data
    },
    refetchInterval: 30_000,
  })
}

export function useActivityDashboard() {
  return useQuery({
    queryKey: activityDashboardKey,
    queryFn: async () => {
      const res = await api.get<ActivityDashboardDto>('/api/dashboard/activities')
      return res.data
    },
    refetchInterval: 30_000,
  })
}

export function useLiveExecutions() {
  return useQuery({
    queryKey: liveExecutionsKey,
    queryFn: async () => {
      const res = await api.get<PagedResult<ExecutionSummaryDto>>('/api/executions', {
        params: { status: 'Running', pageSize: 50 },
      })
      return res.data
    },
    refetchInterval: 30_000,
  })
}

/** Prefixo da grade "Atividades do periodo": o tempo real invalida todas as paginas de uma vez. */
export const periodExecutionsKey = ['executions', 'period'] as const

/**
 * Grade "Atividades do periodo" do Painel Workflow: ultima execucao por atividade no periodo,
 * em qualquer status, agrupada antes de paginar no servidor. Usa o endpoint proprio do Painel, que devolve o
 * projeto ativo inteiro (qualquer dono, qualquer squad); o `/api/executions` da tela de
 * Execucoes segue com as regras dela.
 */
export function usePeriodExecutions(range: { from?: string; to?: string }, page: number, pageSize = 10) {
  return useQuery({
    queryKey: [...periodExecutionsKey, range.from ?? null, range.to ?? null, page, pageSize],
    queryFn: async () => {
      const res = await api.get<PagedResult<ExecutionSummaryDto>>('/api/dashboard/executions', {
        params: { from: range.from ?? undefined, to: range.to ?? undefined, page, pageSize },
      })
      return res.data
    },
    placeholderData: (previous) => previous,
    refetchInterval: 30_000,
  })
}

// Grafico "Tempo de desenvolvimento": ultimas 10 execucoes do escopo do painel, com o
// tempo dos agentes e o tempo dos hooks de cada uma.
export function useDevelopmentTime() {
  return useQuery({
    queryKey: developmentTimeKey,
    queryFn: async () => {
      const res = await api.get<DevelopmentTimeDto>('/api/dashboard/development-time')
      return res.data
    },
    refetchInterval: 30_000,
  })
}

// Drawer "Visualizar" da tabela ao vivo. So busca com uma execucao selecionada; enquanto
// o drawer esta aberto acompanha o andamento (hooks novos, fim da execucao).
export function useDashboardExecutionDetail(executionId: string | null) {
  return useQuery({
    queryKey: [...dashboardExecutionDetailKey, executionId],
    queryFn: async () => {
      const res = await api.get<DashboardExecutionDetailDto>(`/api/dashboard/executions/${executionId}`)
      return res.data
    },
    enabled: !!executionId,
    refetchInterval: 30_000,
  })
}
