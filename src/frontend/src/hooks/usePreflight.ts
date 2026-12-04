import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { createPreflightConnection } from '../lib/signalr'
import type {
  BasePreflightDto,
  InstallResultDto,
  PreflightGateDto,
  PreflightStepEvent,
  ToolPathsResultDto,
  UserPreflightDto,
  VerifyReadinessResult,
} from '../types/api'

/** Fase 0: base runtime (.NET SDK, Node, WebView2). Sem cache — sempre revalida. */
export function useBasePreflight() {
  return useQuery({
    queryKey: ['preflight', 'base'],
    queryFn: async () => (await api.get<BasePreflightDto>('/api/preflight')).data,
    staleTime: 0,
  })
}

/**
 * Verificacao pos-login (RIC-165): re-sonda a LLM padrao (smoke) e grava no snapshot
 * — fonte unica do header/IA & Integracoes — e concilia as notificacoes de pre-requisito
 * no sino. Ao concluir, invalida o status das CLIs e as notificacoes para a UI refletir.
 */
export function useVerifyReadiness() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () => (await api.post<VerifyReadinessResult>('/api/preflight/verify')).data,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['llm-cli-status'] })
      qc.invalidateQueries({ queryKey: ['notifications'] })
    },
  })
}

/** Caminhos das ferramentas JA persistidos do usuario (RIC-169). Alimenta o formulario
 *  manual em Configuracao pessoal > Ambiente. */
export function useToolPaths() {
  return useQuery({
    queryKey: ['tool-paths'],
    queryFn: async () => (await api.get<ToolPathsResultDto>('/api/preflight/tool-paths')).data,
    staleTime: 60_000,
  })
}

/** Salva os caminhos das ferramentas informados manualmente pelo usuario (RIC-169).
 *  Valor null limpa o cadastro da ferramenta. O backend roteia cada chave para a sua
 *  residencia (CLIs de LLM em llmProviders[].resolvedPath) e recusa binario invalido. */
export function useSetToolPaths() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (paths: Record<string, string | null>) =>
      (await api.put<ToolPathsResultDto>('/api/preflight/tool-paths', paths)).data,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['tool-paths'] })
      qc.invalidateQueries({ queryKey: ['preflight'] })
      qc.invalidateQueries({ queryKey: ['llm-cli-status'] })
      qc.invalidateQueries({ queryKey: ['notifications'] })
    },
  })
}

/** Fase 1: providers do usuario logado com veredito funcional e o gate `>= 1`. */
export function useUserPreflight(projectId?: string) {
  const q = projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''
  return useQuery({
    queryKey: ['preflight', 'user', projectId ?? 'active'],
    queryFn: async () => (await api.get<UserPreflightDto>(`/api/preflight/user${q}`)).data,
    staleTime: 0,
  })
}

/** Gate consolidado de configuracao pos-login (RIC-157): descoberta de caminhos
 * pendente e/ou trava por falta de LLM funcional. Sem cache — sempre revalida. */
export function usePreflightGate(projectId?: string) {
  const q = projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''
  return useQuery({
    queryKey: ['preflight', 'gate', projectId ?? 'active'],
    queryFn: async () => (await api.get<PreflightGateDto>(`/api/preflight/gate${q}`)).data,
    staleTime: 0,
  })
}

/** Roda a descoberta de caminhos das ferramentas (via `where`) e PERSISTE no usuario
 * (POST /api/preflight/tool-paths). Retorna o resultado por ferramenta (RIC-156/157). */
export async function discoverToolPaths(): Promise<ToolPathsResultDto> {
  return (await api.post<ToolPathsResultDto>('/api/preflight/tool-paths')).data
}

/**
 * Instala os pre-requisitos informados via PreflightHub, emitindo cada passo por
 * `onStep` (log textual + barra de progressao). Abre e fecha a conexao SignalR.
 */
export async function installPrerequisites(
  keys: string[],
  onStep: (ev: PreflightStepEvent) => void,
): Promise<InstallResultDto[]> {
  const connection = createPreflightConnection()
  connection.on('PreflightStep', (ev: PreflightStepEvent) => onStep(ev))
  await connection.start()
  try {
    return await connection.invoke<InstallResultDto[]>('Install', keys)
  } finally {
    connection.off('PreflightStep')
    await connection.stop()
  }
}
