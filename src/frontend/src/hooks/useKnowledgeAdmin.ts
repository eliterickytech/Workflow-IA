import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  FolderSourceDto,
  KnowledgeHealthDto,
  RagDocumentDetailDto,
  RagDocumentsPageDto,
} from '../types/api'

// Administração do conhecimento (RAG) — leitura de /api/knowledge-admin.

export function useKnowledgeHealth() {
  return useQuery({
    queryKey: ['knowledge-admin', 'health'],
    queryFn: async () => (await api.get<KnowledgeHealthDto>('/api/rag/health')).data,
    staleTime: 60_000,
  })
}

export function useRagDocuments(category: string | null, search: string, page: number, pageSize = 25) {
  return useQuery({
    queryKey: ['knowledge-admin', 'documents', category ?? 'all', search, page, pageSize],
    queryFn: async () => {
      const params: Record<string, string | number> = { page, pageSize }
      if (category) params.category = category
      if (search.trim()) params.search = search.trim()
      return (await api.get<RagDocumentsPageDto>('/api/rag/documents', { params })).data
    },
    staleTime: 60_000,
    placeholderData: (prev) => prev, // paginação sem "piscar"
  })
}

export function useRagDocument(source: string | null) {
  return useQuery({
    queryKey: ['knowledge-admin', 'document', source],
    queryFn: async () =>
      (await api.get<RagDocumentDetailDto>('/api/rag/documents/detail', { params: { source } })).data,
    enabled: !!source,
    staleTime: 5 * 60_000,
  })
}

export function useFolderSources() {
  return useQuery({
    queryKey: ['knowledge-admin', 'folder-sources'],
    queryFn: async () => (await api.get<FolderSourceDto[]>('/api/rag/sources')).data,
    staleTime: 5 * 60_000,
  })
}

/** Reindexação completa das pastas de documentos. Operação longa. */
export function useReindexAll() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      const docs = await api.post('/api/rag/reindex', {})
      return { docs: docs.data }
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['knowledge-admin'] }) },
  })
}

/** Cores estáveis por categoria/lane — variáveis do tema (claro e escuro). */
const LANE_COLORS = [
  'var(--blue)', 'var(--green)', 'var(--orange)', 'var(--indigo)',
  'var(--red)', 'var(--aqua)', 'var(--pink)', 'var(--tt-primary)',
]

export function laneColor(key: string): string {
  let h = 0
  for (let i = 0; i < key.length; i++) h = (h * 31 + key.charCodeAt(i)) >>> 0
  return LANE_COLORS[h % LANE_COLORS.length]
}
