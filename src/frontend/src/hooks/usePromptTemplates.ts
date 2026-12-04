import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  CreatePromptTemplatePayload,
  PromptTemplateDto,
  UpdatePromptTemplatePayload,
} from '../types/api'

/** Lista os prompt templates ativos (colecao prompt_templates). */
export function usePromptTemplates() {
  return useQuery({
    queryKey: ['prompt-templates'],
    queryFn: async () => {
      const res = await api.get<PromptTemplateDto[]>('/api/prompt-templates')
      return res.data
    },
    staleTime: 30_000,
  })
}

/** Inclui um novo prompt template. */
export function useCreatePromptTemplate() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreatePromptTemplatePayload) => {
      const res = await api.post<PromptTemplateDto>('/api/prompt-templates', payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['prompt-templates'] }),
  })
}

/** Edita um prompt template existente. */
export function useUpdatePromptTemplate() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdatePromptTemplatePayload }) => {
      const res = await api.put<PromptTemplateDto>(`/api/prompt-templates/${id}`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['prompt-templates'] }),
  })
}

/** Desativa (remove do catalogo) um prompt template. */
export function useDeletePromptTemplate() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/api/prompt-templates/${id}`)
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ['prompt-templates'] }),
  })
}
