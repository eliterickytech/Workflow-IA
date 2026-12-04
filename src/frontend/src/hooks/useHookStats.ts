import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'

// Tipos co-localizados (RIC-51 / HOOKS-2) — espelham HookStatDto/HookStatsResponse
// do backend. Ficam aqui (nao em types/api.ts) para nao colidir com WIP em curso.
export interface HookStatDto {
  hookName: string
  fires: number
  oks: number
  warns: number
  blocks: number
  avgDurationMs: number
  lastFireAt?: string | null
  /** Disparos dentro de uma atividade (evento com execucao). */
  activityFires: number
  /** Media de disparos por atividade do projeto no periodo (mesmo denominador para todos os hooks). */
  perActivity: number
  /** Disparos por dia, do mais antigo ao de hoje. */
  daily?: number[] | null
}

export interface HookStatsResponse {
  days: number
  totalEvents: number
  hooks: HookStatDto[]
  /** Atividades com algum hook disparado no periodo. */
  totalActivities: number
}

/** Painel de efetividade dos hooks (RIC-51): agregado por hook nos ultimos N dias. */
export function useHookStats(days = 30) {
  return useQuery({
    queryKey: ['hook-stats', days],
    queryFn: async () => {
      const res = await api.get<HookStatsResponse>('/api/hook-events/stats', { params: { days } })
      return res.data
    },
    staleTime: 30_000,
  })
}
