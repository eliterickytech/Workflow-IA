import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import { startActivityExecution } from '../lib/executionLaunch'
import type {
  ActivitiesSummaryDto,
  ActivityDto,
  ExecutionDto,
  PagedResult,
  SubProjectDto,
  UserProjectDto,
  WorkflowSummaryDto,
} from '../types/api'

/** Workflows para executar uma atividade no Portal. O Harness fica de fora: ele e o nome que a
 *  atividade recebe quando a propria sessao do harness (CLI ou chat do editor) a conduz. */
export function useWorkflowOptions() {
  return useQuery({
    queryKey: ['workflows', 'active'],
    queryFn: async () => {
      const res = await api.get<WorkflowSummaryDto[]>('/api/workflows')
      return res.data.filter((w) => w.isActive && w.catalogKey !== 'harness')
    },
    staleTime: 5 * 60_000,
  })
}

/** Projetos que o usuario logado tem acesso (com role). Source: GET /api/users/me/projects. */
export function useMyProjects() {
  return useQuery({
    queryKey: ['me', 'projects'],
    queryFn: async () => {
      const res = await api.get<UserProjectDto[]>('/api/users/me/projects')
      return res.data
    },
    staleTime: 5 * 60_000,
  })
}

/** Sub-projetos. Filtra por projectId quando informado (backend usa
 * `GET /api/subprojects?projectId=...`). Lista vazia se o backend nao tiver
 * sub-projetos cadastrados para esse projeto. */
export function useSubProjects(projectId?: string) {
  return useQuery({
    queryKey: ['sub-projects', projectId ?? 'all'],
    queryFn: async () => {
      const params = projectId ? { projectId } : undefined
      const res = await api.get<SubProjectDto[] | PagedResult<SubProjectDto>>('/api/subprojects', { params })
      const data = res.data as unknown
      if (Array.isArray(data)) return data as SubProjectDto[]
      return ((data as PagedResult<SubProjectDto>).items ?? []) as SubProjectDto[]
    },
    staleTime: 5 * 60_000,
  })
}

export interface ActivityFilters {
  status?: string
  search?: string
  page?: number
  pageSize?: number
}

export function useActivity(id: string | undefined) {
  return useQuery({
    queryKey: ['activities', 'detail', id],
    queryFn: async () => {
      const res = await api.get<ActivityDto>(`/api/activities/${id}`)
      return res.data
    },
    enabled: !!id,
    refetchInterval: 30_000,
  })
}

export function useActivities(filters: ActivityFilters) {
  return useQuery({
    queryKey: ['activities', 'list', filters],
    queryFn: async () => {
      const res = await api.get<PagedResult<ActivityDto>>('/api/activities', { params: filters })
      return res.data
    },
    refetchInterval: 30_000,
    placeholderData: (prev) => prev,
  })
}

/** KPIs por situacao sobre o conjunto inteiro (todas as paginas) que casa com a
 * busca. Ignora status (os cards SAO o detalhamento) e paginacao — por isso vem
 * do endpoint /summary e nao da contagem da pagina corrente. */
export function useActivitiesSummary(search?: string) {
  return useQuery({
    queryKey: ['activities', 'summary', search ?? ''],
    queryFn: async () => {
      const res = await api.get<ActivitiesSummaryDto>('/api/activities/summary', {
        params: { search: search || undefined },
      })
      return res.data
    },
    refetchInterval: 30_000,
    placeholderData: (prev) => prev,
  })
}

export interface CreateActivityPayload {
  code: string
  title: string
  description: string
  sprint: string
  workflowId: string
  projectId: string
  /** Estimativa cru (story point). Obrigatório > 0 — backend valida. */
  estimate: number
  subProjectIds?: string[]
}

export function useCreateActivity() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateActivityPayload) => {
      const res = await api.post<ActivityDto>('/api/activities', payload)
      return res.data
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['activities'] })
    },
  })
}

export function useUpdateActivitySubProjects() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, subProjectIds }: { id: string; subProjectIds: string[] }) => {
      const res = await api.put<ActivityDto>(`/api/activities/${id}/sub-projects`, { subProjectIds })
      return res.data
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['activities'] })
    },
  })
}

export function useExecuteActivity() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, llmProviderId, executionRouteMode, executionChannel, requestId }: {
      id: string
      llmProviderId?: string
      executionRouteMode?: 'api' | 'cli'
      executionChannel?: string
      requestId?: string
    }) => {
      const body = {
        llmProviderId: llmProviderId ?? null,
        executionRouteMode: executionRouteMode ?? null,
        executionChannel: executionChannel ?? 'Local',
        requestId: requestId ?? crypto.randomUUID(),
      }
      return startActivityExecution(id, body)
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['activities'] })
    },
  })
}

/** Cancela no Portal a execucao em aberto da atividade (POST /api/executions/{id}/cancel), o mesmo
 *  caminho do botao Cancelar da tela da execucao. O motivo fica registrado na execucao. */
export function useCancelActivityExecution() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ executionId, reason }: { executionId: string; reason?: string }) =>
      (await api.post<ExecutionDto>(`/api/executions/${executionId}/cancel`, { reason })).data,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['activities'] })
      queryClient.invalidateQueries({ queryKey: ['executions'] })
    },
  })
}
