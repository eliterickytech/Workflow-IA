import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

// Contratos do backend (RIC-63). Enums vem como numero (a API nao usa
// JsonStringEnumConverter); mapeamos para rotulo no front.
export interface CatalogFamilyStatus {
  family: string
  aggregateHash: string
  totalCount: number
  driftCount: number
}

export interface CatalogSyncStatus {
  repoAvailable: boolean
  lastScannedAt: string | null
  lastSynchronizedAt?: string | null
  families: CatalogFamilyStatus[]
}

export interface CatalogSyncItemResult {
  family: string
  key: string
  kind: number // ECatalogDriftKind
  action: string // import | export | conflict | none | skipped
}

export interface CatalogSyncRunResult {
  runId: string
  mode: number
  repoAvailable: boolean
  items: CatalogSyncItemResult[]
  counts: Record<string, number>
}

export const DRIFT_KIND_LABEL: Record<number, string> = {
  0: 'Sincronizado',
  1: 'Arquivo alterado',
  2: 'DB alterado',
  3: 'Conflito',
  4: 'Novo no arquivo',
  5: 'Orfao no DB',
}

/** Verificacao de conteudo, sem sincronizar. Revalida ao abrir e a cada 60s. */
export function useCatalogSyncStatus(projectId?: string, enabled = true, refetchInterval: number | false = 60_000) {
  return useQuery({
    queryKey: ['catalog-sync', projectId ?? 'active'],
    queryFn: async ({ signal }) => (await api.get<CatalogSyncStatus>(`/api/catalog-sync/status${projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''}`, { signal })).data,
    enabled,
    staleTime: 0,
    refetchOnMount: 'always',
    refetchOnWindowFocus: false,
    refetchInterval,
  })
}

export type CatalogSyncMode = 'dry-run' | 'apply' | 'seed'

/** Direcao opcional (RIC-176): restringe o run as familias daquela direcao. */
export type CatalogSyncDirection = 'file-to-db' | 'db-to-file'

/** Executa o sync (dry-run|apply), opcionalmente por direcao. Somente Admin no backend. */
export function useRunCatalogSync(projectId?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ mode, direction }: { mode: CatalogSyncMode; direction?: CatalogSyncDirection }) => {
      const path = direction ? `/api/catalog-sync/${direction}` : '/api/catalog-sync/run'
      return (await api.post<CatalogSyncRunResult>(path, { mode, projectId: projectId ?? null })).data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['catalog-sync'] })
      // Apos aplicar, os catalogos podem ter mudado no DB.
      for (const k of ['agents', 'skills', 'tools', 'mcp-servers', 'prompt-templates', 'workflows']) {
        qc.invalidateQueries({ queryKey: [k] })
      }
    },
  })
}

/** Prune explicito (RIC-176): remove os orfaos pendentes (pending-removal).
 *  Unica operacao destrutiva do sincronizador; nunca acontece num Apply. */
export function usePruneCatalogSync(projectId?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () =>
      (await api.post<CatalogSyncRunResult>(`/api/catalog-sync/prune${projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''}`)).data,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['catalog-sync'] })
    },
  })
}

/** Total de itens divergentes (soma do driftCount de todas as familias). */
export function useCatalogDriftCount(): number {
  const { data } = useCatalogSyncStatus()
  return data?.families.reduce((sum, f) => sum + f.driftCount, 0) ?? 0
}
