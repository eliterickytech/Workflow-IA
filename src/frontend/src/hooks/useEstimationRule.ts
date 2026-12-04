import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export type EstimationUnit = 'points' | 'hours' | 'days'

export interface EstimationRuleDto {
  unit: EstimationUnit
  hoursPerPoint: number
  daysPerPoint: number
  updatedAt: string
  updatedBy?: string | null
}

export interface UpdateEstimationRulePayload {
  unit?: EstimationUnit
  hoursPerPoint?: number
  daysPerPoint?: number
}

export function useEstimationRule() {
  return useQuery({
    queryKey: ['estimation-rule'],
    queryFn: async () => {
      const res = await api.get<EstimationRuleDto>('/api/admin/estimation-rule')
      return res.data
    },
    staleTime: 60_000,
  })
}

export function useUpdateEstimationRule() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: UpdateEstimationRulePayload) => {
      const res = await api.put<EstimationRuleDto>('/api/admin/estimation-rule', payload)
      return res.data
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['estimation-rule'] }) },
  })
}

/** Rótulo curto da unidade para uso em labels e badges. */
export function unitLabel(unit: EstimationUnit | string | null | undefined): string {
  switch (unit) {
    case 'points': return 'pontos'
    case 'hours':  return 'horas'
    case 'days':   return 'dias'
    default:       return '—'
  }
}

/** Sufixo a anexar a um número (1 ponto / 3 pontos / 1 dia / 3 dias / 1 hora / 3 horas). */
export function unitSuffix(unit: EstimationUnit | string | null | undefined, value: number): string {
  const plural = Math.abs(value) !== 1
  switch (unit) {
    case 'points': return plural ? 'pontos' : 'ponto'
    case 'hours':  return plural ? 'horas'  : 'hora'
    case 'days':   return plural ? 'dias'   : 'dia'
    default:       return ''
  }
}
