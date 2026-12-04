import { api } from './api'
import type { ActivityDto, ExecutionDto } from '../types/api'

export interface ExecutionLaunchRequest {
  llmProviderId: string | null
  executionRouteMode: 'api' | 'cli' | null
  executionChannel: string
  requestId: string
}

/** Perda da resposta consulta o mesmo job; nunca dispara outro POST automaticamente. */
export async function startActivityExecution(activityId: string, request: ExecutionLaunchRequest): Promise<ExecutionDto> {
  try {
    return (await api.post<ExecutionDto>(`/api/activities/${activityId}/execute`, request)).data
  } catch (error) {
    if ((error as { response?: unknown }).response) throw error
    try {
      const job = (await api.get<ExecutionDto>(`/api/executions/${request.requestId}`)).data
      const activity = (await api.get<ActivityDto>(`/api/activities/${activityId}`)).data
      if (activity.lastExecutionId !== job.id) throw error
      return job
    }
    catch { throw error }
  }
}
