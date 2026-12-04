import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  AddMcpToolPayload,
  CreateMcpServerPayload,
  McpServerDto,
  UpdateMcpServerPayload,
} from '../types/api'

export const mcpServersKey = ['mcp-servers'] as const

export function useMcpImplementations() {
  return useQuery({
    queryKey: ['mcp-implementations'],
    queryFn: async () => (await api.get<Array<{ key: string; command: string; transport: string; serverUrl: string }>>('/api/mcp/servers/implementations')).data,
    staleTime: 300_000,
  })
}

/** Lista os servidores MCP (inclui inativos — admin). */
export function useMcpServers() {
  return useQuery({
    queryKey: mcpServersKey,
    queryFn: async () => {
      const res = await api.get<McpServerDto[]>('/api/mcp/servers')
      return res.data
    },
    staleTime: 30_000,
  })
}

export function useCreateMcpServer() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateMcpServerPayload) => {
      const res = await api.post<McpServerDto>('/api/mcp/servers', payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

export function useUpdateMcpServer() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateMcpServerPayload }) => {
      const res = await api.put<McpServerDto>(`/api/mcp/servers/${id}`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

export function useDeactivateMcpServer() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const res = await api.delete<McpServerDto>(`/api/mcp/servers/${id}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

/** Habilita o servidor: o backend roda o handshake tools/list, reconcilia as
 * tools cadastradas e sincroniza o catalogo antes de ativar (RIC-62/D3). */
export function useActivateMcpServer() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const res = await api.post<McpServerDto>(`/api/mcp/servers/${id}/activate`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

export function useSetMcpToolEnabled() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, toolId, isEnabled }: { id: string; toolId: string; isEnabled: boolean }) => {
      const res = await api.patch<McpServerDto>(`/api/mcp/servers/${id}/tools/${toolId}`, { isEnabled })
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

export function useAddMcpTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: AddMcpToolPayload }) => {
      const res = await api.post<McpServerDto>(`/api/mcp/servers/${id}/tools`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}

export function useRemoveMcpTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, toolId }: { id: string; toolId: string }) => {
      const res = await api.delete<McpServerDto>(`/api/mcp/servers/${id}/tools/${toolId}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: mcpServersKey }),
  })
}
