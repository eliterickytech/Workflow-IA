import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export interface RoiSettingsDto {
  hourlyRateUsd: number
  manualHoursPerWorkflow: Record<string, number>
  updatedAt: string
  updatedBy?: string | null
}

export interface UpdateRoiSettingsPayload {
  hourlyRateUsd?: number
  manualHoursPerWorkflow?: Record<string, number>
}

/** Configuração de ROI do projeto do usuário (project_settings.roi). */
export function useRoiSettings() {
  return useQuery({
    queryKey: ['roi-settings'],
    queryFn: async () => {
      const res = await api.get<RoiSettingsDto>('/api/admin/roi-settings')
      return res.data
    },
    staleTime: 60_000,
  })
}

export function useUpdateRoiSettings() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: UpdateRoiSettingsPayload) => {
      const res = await api.put<RoiSettingsDto>('/api/admin/roi-settings', payload)
      return res.data
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['roi-settings'] }) },
  })
}
