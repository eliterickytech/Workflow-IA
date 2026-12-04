import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { AuditLogDto, PagedResult } from '../types/api'

export interface AuditLogFilters {
  /** Limite inferior (ISO UTC) derivado do periodo selecionado. */
  from?: string
  /** Limite superior (ISO UTC), opcional. */
  to?: string
  page: number
  pageSize: number
  /** Filtro server-side por action (quando informado). */
  action?: string
  /** Filtro server-side por ator (userId). */
  actorUserId?: string
}

/**
 * Trilha de auditoria (GET /api/audit-logs, admin-only). A tela busca uma janela
 * (por periodo) e faz o refino fino (categoria/resultado/actor/busca) e a
 * paginacao de exibicao no cliente, no mesmo espirito do prototipo. Mantem a
 * pagina anterior via `placeholderData` para evitar flicker ao trocar filtros.
 */
export function useAuditLogs(filters: AuditLogFilters) {
  return useQuery({
    queryKey: ['audit-logs', 'list', filters],
    queryFn: async () => {
      const res = await api.get<PagedResult<AuditLogDto>>('/api/audit-logs', { params: filters })
      return res.data
    },
    refetchInterval: 30_000,
    placeholderData: (prev) => prev,
  })
}
