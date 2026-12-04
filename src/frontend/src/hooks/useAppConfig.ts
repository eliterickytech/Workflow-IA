import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { AppConfigDto } from '../types/api'

/** Config do app (ambiente + projeto ativo) para o cabecalho (RIC-93). */
export function useAppConfig() {
  return useQuery({
    queryKey: ['app-config'],
    queryFn: async () => {
      const res = await api.get<AppConfigDto>('/api/config')
      return res.data
    },
    staleTime: 300_000,
  })
}
