import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { LlmChannel, LlmModelInput, LlmProviderCliStatusDto, LlmProviderDto, LlmProviderReadinessDto } from '../types/api'

/** Catalogo de provedores LLM ativos (llm_providers) para os tiles do wizard. */
export function useLlmProviders(projectId?: string) {
  return useQuery({
    queryKey: projectId ? ['llm-providers', projectId] : ['llm-providers'],
    queryFn: async () => {
      const res = await api.get<LlmProviderDto[]>(`/api/llm-providers${statusQuery(projectId)}`)
      return res.data
    },
    staleTime: 300_000,
  })
}

function statusQuery(projectId?: string): string {
  return projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''
}

/**
 * Status das CLIs para a tela "Provedores LLM": CARREGA do banco (snapshot). O
 * backend sonda a CLI so na 1a vez; a tela nao re-sonda a cada abertura. staleTime
 * alto: e um snapshot, so muda por re-teste explicito no slider (invalidacao).
 */
export function useLlmCliStatus(projectId?: string) {
  return useQuery({
    queryKey: ['llm-cli-status', projectId ?? 'active'],
    queryFn: async () => {
      const res = await api.get<LlmProviderCliStatusDto[]>(`/api/llm-providers/cli-status${statusQuery(projectId)}`)
      return res.data
    },
    staleTime: 300_000,
  })
}

/** Re-sonda a CLI de UM provider e regrava o snapshot (slider: apos instalar/
 *  autenticar/testar). Invalida o cache de status para a grid refletir. */
export function useReprobeLlmCli(projectId?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (providerId: string) => {
      const res = await api.post<LlmProviderCliStatusDto>(
        `/api/llm-providers/${encodeURIComponent(providerId)}/cli-status/reprobe${statusQuery(projectId)}`)
      return res.data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['llm-cli-status'] })
    },
  })
}

/**
 * Prontidao por provider para o usuario atual (RIC-117): habilita no modal so
 * o que da pra executar e evita disparo que morreria em Failed. Espelha a
 * mesma regra do backend (ILlmProviderReadinessService).
 */
export function useLlmProviderReadiness() {
  return useQuery({
    queryKey: ['llm-providers', 'readiness'],
    queryFn: async () => {
      const res = await api.get<LlmProviderReadinessDto[]>('/api/llm-providers/readiness')
      return res.data
    },
    staleTime: 30_000,
  })
}

/**
 * Regra de usabilidade — igual a do backend: usavel se tem token de API OU se a
 * CLI esta instalada e NAO foi verificada como nao-autenticada. "Nao
 * verificavel" (null) nao bloqueia.
 */
export function isProviderUsable(readiness: LlmProviderReadinessDto | undefined): boolean {
  if (!readiness) return true
  return readiness.apiKeyReady || (readiness.cliInstalled && readiness.cliAuthenticated !== false)
}

/**
 * Canal de execucao da LLM DEFAULT do usuario ("None" | "ApiKey" | "Cli"), do
 * snapshot no backend (sem probe). Fonte para habilitar/desabilitar os fluxos que
 * dependem da LLM (Pergunte para a IA, Refinamento): "None" => desabilitar.
 */
export function useDefaultLlmChannel() {
  return useQuery({
    queryKey: ['llm-providers', 'default-channel'],
    queryFn: async () => {
      const res = await api.get<{ channel: LlmChannel }>('/api/llm-providers/default-channel')
      return res.data.channel
    },
    staleTime: 30_000,
  })
}

/**
 * Grava o catalogo de modelos de um provider (RIC-216). Envia a LISTA INTEIRA
 * porque a regra "exatamente um padrao" so pode ser avaliada com o conjunto — o
 * backend recusa sem padrao, com dois padroes ou com nome repetido.
 */
export function useSetProviderModels() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ providerId, models }: { providerId: string; models: LlmModelInput[] }) =>
      (await api.put<LlmProviderDto>(`/api/llm-providers/${providerId}/models`, models)).data,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['llm-providers'] })
    },
  })
}
