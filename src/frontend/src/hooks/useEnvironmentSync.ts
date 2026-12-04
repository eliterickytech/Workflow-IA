import { useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { createEnvironmentSyncConnection } from '../lib/signalr'
import type { SyncProgressEvent, SyncStateDto } from '../types/api'

export const environmentSyncKey = ['environment-sync'] as const

/** Estado atual da Sincronizacao do Ambiente do usuario no projeto ativo. */
export function useSyncState(enabled = true, projectId?: string, includeCatalog = false) {
  return useQuery({
    queryKey: [...environmentSyncKey, projectId ?? 'active', ...(includeCatalog ? ['unified'] : [])],
    queryFn: async ({ signal }) => (await api.get<SyncStateDto>(`/api/environment-sync${projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''}${includeCatalog ? `${projectId ? '&' : '?'}includeCatalog=true` : ''}`, { signal })).data,
    enabled,
    staleTime: 0,
    refetchOnWindowFocus: false,
    refetchOnMount: 'always',
    refetchInterval: query => query.state.data?.processes.some(p => p.status === 'Running') ? 3000 : false,
  })
}

export function useInvalidateSyncState() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: environmentSyncKey })
}

/**
 * Roda a sincronizacao pelo EnvironmentSyncHub (RIC-197), no padrao do
 * installPrerequisites: abre a conexao, escuta `SyncProgress` (processo, status,
 * item corrente, N de M — o contador assertivo da tela), invoca `Run` e encerra.
 * `key` re-executa um unico processo (retry por item).
 */
export async function runEnvironmentSync(
  onStep: (ev: SyncProgressEvent) => void,
  key?: string,
  projectId?: string,
): Promise<SyncStateDto> {
  const connection = createEnvironmentSyncConnection()
  connection.on('SyncProgress', onStep)
  try {
    await connection.start()
    return projectId
      ? await connection.invoke<SyncStateDto>('RunProject', key ?? null, projectId)
      : await connection.invoke<SyncStateDto>('Run', key ?? null)
  } finally {
    connection.off('SyncProgress')
    await connection.stop()
  }
}
