import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  McpCredentialDto,
  TestConnectionRequest,
  TestConnectionResult,
  UpdateUserSettingsRequest,
  UserSettingsDto,
} from '../types/api'

/** Query string ?projectId= quando um projeto e escolhido no wizard; vazio deixa
 *  o backend escopar pelo projeto do token (JWT). */
function projectQuery(projectId?: string): string {
  return projectId ? `?projectId=${encodeURIComponent(projectId)}` : ''
}

/** Configuracao pessoal do usuario logado (wizard RIC-17), escopada ao projeto
 *  informado (ou ao projeto do token). O PAT nunca vem em claro — so patConfigured
 *  + patLast4. */
export function useMySettings(projectId?: string) {
  return useQuery({
    queryKey: ['my-settings', projectId ?? 'active'],
    queryFn: async () => {
      const res = await api.get<UserSettingsDto>(`/api/users/me/settings${projectQuery(projectId)}`)
      return res.data
    },
    staleTime: 30_000,
  })
}

export function useUpdateMySettings(projectId?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: UpdateUserSettingsRequest) => {
      const res = await api.put<UserSettingsDto>(`/api/users/me/settings${projectQuery(projectId)}`, payload)
      return res.data
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['my-settings'] })
      qc.invalidateQueries({ queryKey: ['my-mcp-credentials'] })
    },
  })
}

/** Liga um provider LLM como default do usuario (toggle single-select): ligar um
 *  desliga o anterior; providerId null desliga o default. So liga cadastrado. RIC-139. */
export function useSetDefaultLlmProvider(projectId?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (providerId: string | null) => {
      const res = await api.put<{ providerId: string | null }>(
        `/api/users/me/default-llm-provider${projectQuery(projectId)}`,
        { providerId },
      )
      return res.data.providerId
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['my-settings'] })
    },
  })
}

/** Testa a conexao com o tracker/repositorio usando as credenciais informadas
 *  (PAT vazio = usa o ja configurado do projeto escopado, decifrado no backend).
 *  Nao persiste nada. */
export function useTestConnection(projectId?: string) {
  return useMutation({
    mutationFn: async (payload: TestConnectionRequest) => {
      const res = await api.post<TestConnectionResult>(
        `/api/users/me/settings/test-connection${projectQuery(projectId)}`, payload)
      return res.data
    },
  })
}

/** MCPs ativos no projeto que pedem token do usuario, com a situacao de cada credencial.
 *  A lista sai do catalogo: o admin ativa/desativa, a tela acompanha. */
export function useMyMcpCredentials(projectId?: string) {
  return useQuery({
    queryKey: ['my-mcp-credentials', projectId ?? 'active'],
    queryFn: async () => {
      const res = await api.get<McpCredentialDto[]>(`/api/users/me/mcp-credentials${projectQuery(projectId)}`)
      return res.data
    },
    staleTime: 30_000,
  })
}

/** Sobe o MCP com o token (o digitado ou, vazio, o do banco) e pede a lista de tools. Nao grava. */
export function useTestMcpCredential(projectId?: string) {
  return useMutation({
    mutationFn: async ({ mcpServerId, apiToken }: { mcpServerId: string; apiToken?: string | null }) => {
      const res = await api.post<TestConnectionResult>(
        `/api/users/me/mcp-credentials/${encodeURIComponent(mcpServerId)}/test${projectQuery(projectId)}`,
        { apiToken: apiToken || null })
      return res.data
    },
  })
}
