import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { createOrchestratorConnection, startHubConnection } from '../lib/signalr'
import type {
  DbScriptDto,
  DbScriptInput,
  DbScriptRunDto,
  DbScriptRunPayload,
  DbScriptTenantDto,
  DbScriptVersionDto,
} from '../types/api'

const scriptsKey = ['db-scripts']
const runsKey = (scriptId?: string | null) => ['db-scripts', 'runs', scriptId ?? 'all']

/** Scripts do projeto ativo, inclusive os inativos (importados aguardando conversao). */
export function useDbScripts() {
  return useQuery({
    queryKey: scriptsKey,
    queryFn: async () => (await api.get<DbScriptDto[]>('/api/db-scripts', { params: { includeInactive: true } })).data,
    staleTime: 30_000,
  })
}

export function useDbScriptVersions(id: string | null) {
  return useQuery({
    queryKey: ['db-scripts', 'versions', id],
    queryFn: async () => (await api.get<DbScriptVersionDto[]>(`/api/db-scripts/${id}/versions`)).data,
    enabled: !!id,
  })
}

export function useSaveDbScript() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, input }: { id: string | null; input: DbScriptInput }) =>
      (id
        ? await api.put<DbScriptDto>(`/api/db-scripts/${id}`, input)
        : await api.post<DbScriptDto>('/api/db-scripts', input)).data,
    onSuccess: () => qc.invalidateQueries({ queryKey: scriptsKey }),
  })
}

export function useDeactivateDbScript() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/db-scripts/${id}`) },
    onSuccess: () => qc.invalidateQueries({ queryKey: scriptsKey }),
  })
}

export function useDbScriptTenants(environment: string, enabled = true) {
  return useQuery({
    queryKey: ['db-scripts', 'tenants', environment],
    queryFn: async () => (await api.get<DbScriptTenantDto[]>('/api/db-scripts/tenants', { params: { environment } })).data,
    enabled: enabled && !!environment,
    staleTime: 5 * 60_000,
    retry: false,
  })
}

/**
 * Execucoes do script. Enquanto houver alguma em fila ou rodando, consulta a cada 3s: e o
 * fallback de quando o evento SignalR nao chega (execucao enfileirada pelo Worker).
 */
export function useDbScriptRuns(scriptId: string | null) {
  return useQuery({
    queryKey: runsKey(scriptId),
    queryFn: async () =>
      (await api.get<DbScriptRunDto[]>('/api/db-scripts/runs', { params: { scriptId: scriptId ?? undefined, limit: 20 } })).data,
    enabled: !!scriptId,
    refetchInterval: (query) =>
      (query.state.data ?? []).some((r) => r.status === 'queued' || r.status === 'running') ? 3_000 : false,
  })
}

export function useStartDbScriptRun() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: DbScriptRunPayload) => (await api.post<DbScriptRunDto>('/api/db-scripts/runs', payload)).data,
    onSuccess: (run) => qc.invalidateQueries({ queryKey: runsKey(run.scriptId) }),
  })
}

export function useCancelDbScriptRun() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => (await api.post<DbScriptRunDto>(`/api/db-scripts/runs/${id}/cancel`)).data,
    onSuccess: (run) => qc.invalidateQueries({ queryKey: runsKey(run.scriptId) }),
  })
}

/** Baixa o CSV gerado pela execucao (o endpoint exige o token, entao vai por blob). */
export async function downloadDbScriptFile(run: DbScriptRunDto, index: number) {
  const res = await api.get<Blob>(`/api/db-scripts/runs/${run.id}/files/${index}`, { responseType: 'blob' })
  const name = run.files[index]?.path.split(/[\\/]/).pop() ?? 'extracao.csv'
  const url = URL.createObjectURL(res.data)
  const link = document.createElement('a')
  link.href = url
  link.download = name
  link.click()
  URL.revokeObjectURL(url)
}

type RunEvent = { id: string; scriptId: string; status: string; percent: number; processed: number; total: number; error: string | null }

/** Barra de progresso em tempo real: aplica o evento DbScriptRunChanged no cache da lista. */
export function useDbScriptRunsRealtime(scriptId: string | null) {
  const qc = useQueryClient()
  useEffect(() => {
    if (!scriptId) return
    const connection = createOrchestratorConnection()
    const onChanged = (event: RunEvent) => {
      if (event.scriptId !== scriptId) return
      const cached = qc.getQueryData<DbScriptRunDto[]>(runsKey(scriptId))
      if (!cached?.some((r) => r.id === event.id) || event.status !== 'running') {
        qc.invalidateQueries({ queryKey: runsKey(scriptId) })
        return
      }
      qc.setQueryData<DbScriptRunDto[]>(runsKey(scriptId), (prev) => prev?.map((r) => r.id !== event.id ? r : {
        ...r,
        status: event.status as DbScriptRunDto['status'],
        error: event.error,
        progress: { ...r.progress, percent: event.percent, processed: event.processed, total: event.total },
      }))
    }
    connection.on('DbScriptRunChanged', onChanged)
    const stop = startHubConnection(connection)
    return () => {
      connection.off('DbScriptRunChanged', onChanged)
      stop()
    }
  }, [qc, scriptId])
}
