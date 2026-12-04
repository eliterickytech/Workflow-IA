import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { HandoffsDto } from '../types/api'

/** Handoffs entre etapas das execucoes do projeto ativo nos ultimos `days` dias. */
export function useHandoffs(days: number) {
  return useQuery({
    queryKey: ['handoffs', days],
    queryFn: async () => {
      const res = await api.get<HandoffsDto>('/api/handoffs', { params: { days } })
      return res.data
    },
    staleTime: 30_000,
  })
}
