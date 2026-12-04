import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { CreateToolPayload, ToolDto, ToolInvokersDto, UpdateToolPayload } from '../types/api'

export const toolsKey = ['tools'] as const

/** Catalogo standalone de tools (colecao tools). */
export function useTools() {
  return useQuery({
    queryKey: [...toolsKey, 'list'],
    queryFn: async () => {
      const res = await api.get<ToolDto[]>('/api/tools')
      return res.data
    },
    staleTime: 30_000,
  })
}

/** Quem invocou a tool pelo gateway MCP nos últimos dias (auditoria). Só busca com id. */
export function useToolInvokers(id: string | null | undefined, days = 30) {
  return useQuery({
    queryKey: [...toolsKey, 'invokers', id, days],
    queryFn: async () => {
      const res = await api.get<ToolInvokersDto>(`/api/tools/${id}/invokers`, { params: { days } })
      return res.data
    },
    enabled: !!id,
    staleTime: 30_000,
  })
}

export function useCreateTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateToolPayload) => {
      const res = await api.post<ToolDto>('/api/tools', payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: toolsKey }),
  })
}

export function useUpdateTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateToolPayload }) => {
      const res = await api.put<ToolDto>(`/api/tools/${id}`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: toolsKey }),
  })
}

export function useDeleteTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/api/tools/${id}`)
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: toolsKey }),
  })
}
