import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'

/** Trabalho antes/depois pelo explain executionStats (estavel); comparavel exige mesmo ambiente, cenario e nReturned. */
export type MongoWorkComparison = {
  comparable: boolean
  reason: string
  docsBefore: number | null
  docsAfter: number | null
  docsReductionPercent: number | null
  keysBefore: number | null
  keysAfter: number | null
  keysReductionPercent: number | null
  stageBefore: string | null
  stageAfter: string | null
  indexBefore: string | null
  indexAfter: string | null
  leftCollectionScan?: boolean
  proven?: boolean
}
/** Reservado para ganho em producao (APM); hoje sempre nulo. */
export type MongoProductionGain = { source: string; beforeMs: number | null; afterMs: number | null; gainPercent: number | null }
export type MongoComparison = {
  comparable: boolean
  reason: string
  beforeMs: number | null
  afterMs: number | null
  gainPercent: number | null
  measurementKind: string
  work?: MongoWorkComparison | null
  productionGain?: MongoProductionGain | null
}
export type MongoExplainWork = { docsExamined: number; keysExamined: number; returned: number; stage: string; indexName: string | null }
/**
 * Parecer de uma consulta. `problem` (o que esta ruim) e `rationale` (por que fazer) sao opcionais:
 * revisoes antigas nao os tem. `isSuggestion` vem do servidor (recommended/applied com recomendacao).
 */
export type MongoQueryReview = {
  name: string
  collection: string
  queryShape: string
  summary: string
  recommendation: string
  changeStatus: string
  comparison: MongoComparison | null
  problem?: string | null
  rationale?: string | null
  isSuggestion?: boolean
}
/** `hasSuggestion`: null sem parecer confirmado, false sem o que melhorar, true com recomendacao real (regra do servidor). */
export type MongoReview = { id: string; executionId: string; issue: string; repository: string; createdAt: string; status: string; specialistInvoked: boolean; revision: string | null; summary: string | null; recommendation: string | null; queries: MongoQueryReview[] | null; hasSuggestion?: boolean | null }
export type MongoEfficiency = { total: number; analyzed: number; measured: number; regressions: number; items: MongoReview[]; truncated: boolean; workProven?: number }
export type MongoCapture = { id: string; queryName: string; environment: string; collection: string; scenario: string; capturedAt: string; samplesMs: number[]; medianMs: number; returnedCount: number; collectionCount: number; stable: boolean; measurementKind: string; work?: MongoExplainWork | null }
type MongoReviewDetail = { review: MongoReview; captures: MongoCapture[]; history: MongoReview[] }

export function useMongoEfficiency(range?: { from?: string; to?: string }) {
  return useQuery({
    queryKey: ['mongo-efficiency', range?.from, range?.to],
    queryFn: async () => (await api.get<MongoEfficiency>('/api/mongo-reviews/dashboard', { params: range })).data,
    refetchInterval: 30_000,
  })
}

export function useMongoReviewDetail(id: string | null) {
  return useQuery({
    queryKey: ['mongo-review', id],
    queryFn: async () => (await api.get<MongoReviewDetail>(`/api/mongo-reviews/${id}`)).data,
    enabled: id !== null,
  })
}
