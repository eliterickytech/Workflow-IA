import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  AskKnowledgeRequest,
  AskKnowledgeResponse,
  KnowledgeComparisonSummaryDto,
  KnowledgeComparisonWinner,
  KnowledgeQaMessage,
  RetrievalEvalComparison,
} from '../types/api'

const HISTORY_KEY = ['knowledge-qa-history']
const COMPARE_SUMMARY_KEY = ['knowledge-qa-compare-summary']
const GOLDEN_SET_KEY = ['knowledge-qa-compare-golden-set']

/** "Pergunte para IA" (RIC-20): envia pergunta + modo, recebe resposta + fontes.
 * Mutation (acao), nao query cacheada. POST /api/ask-ai/ask. */
export function useKnowledgeQa() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (payload: AskKnowledgeRequest) => {
      const res = await api.post<AskKnowledgeResponse>('/api/ask-ai/ask', payload)
      return res.data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: HISTORY_KEY }),
  })
}

/**
 * Historico do usuario autenticado (RIC-229). O backend filtra pelo usuario do token
 * — nao ha parametro de usuario aqui de proposito.
 */
export function useKnowledgeQaHistory() {
  return useQuery({
    queryKey: HISTORY_KEY,
    queryFn: async () => {
      const res = await api.get<KnowledgeQaMessage[]>('/api/ask-ai/history', { params: { limit: 50 } })
      return res.data
    },
  })
}

/** Apaga a pergunta e, com ela, a resposta — sao um documento so. */
export function useDeleteKnowledgeQaMessage() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/api/ask-ai/history/${id}`)
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: HISTORY_KEY }),
  })
}

/** Placar do comparativo Vetorial x BM25 no projeto ativo (do usuario e geral). */
export function useKnowledgeComparisonSummary(enabled = true) {
  return useQuery({
    queryKey: COMPARE_SUMMARY_KEY,
    enabled,
    queryFn: async () => {
      const res = await api.get<KnowledgeComparisonSummaryDto>('/api/ask-ai/compare/summary')
      return res.data
    },
  })
}

/** "Qual respondeu melhor?" — um voto por comparativo; votar de novo sobrescreve. */
export function useVoteKnowledgeComparison() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async ({ messageId, winner }: { messageId: string; winner: KnowledgeComparisonWinner }) => {
      await api.post(`/api/ask-ai/compare/${messageId}/vote`, { winner })
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: COMPARE_SUMMARY_KEY }),
  })
}

/** Ultima rodada do comparativo no conjunto de referencia; `null` quando nunca rodou (204). */
export function useGoldenSetComparison(enabled = true) {
  return useQuery({
    queryKey: GOLDEN_SET_KEY,
    enabled,
    queryFn: async () => {
      const res = await api.get<RetrievalEvalComparison | ''>('/api/ask-ai/compare/golden-set/latest')
      return res.data ? res.data : null
    },
  })
}

/** Roda o comparativo no conjunto de referencia (sincrono) e atualiza a ultima rodada. */
export function useRunGoldenSetComparison() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async () => {
      const res = await api.post<RetrievalEvalComparison>('/api/ask-ai/compare/golden-set')
      return res.data
    },
    onSuccess: (data) => queryClient.setQueryData(GOLDEN_SET_KEY, data),
  })
}
