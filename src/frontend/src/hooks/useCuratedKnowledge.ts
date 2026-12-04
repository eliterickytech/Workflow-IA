import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

export type KnowledgeKind = 'solution-patterns' | 'playbooks'
export interface KnowledgeItem {
  id: string
  title: string
  problem?: string
  solution?: string
  applicability?: string | null
  objective?: string | null
  trigger?: string | null
  steps?: string[]
  tags: string[]
  sourceIssue?: string | null
  sourceExecutionId?: string | null
  isActive: boolean
  createdAt: string
}
export type KnowledgePayload = Omit<KnowledgeItem, 'id' | 'createdAt'>
export interface ExecutionMemory {
  id: string
  executionId: string
  issue?: string | null
  activityName?: string | null
  workflowName?: string | null
  status: string
  agents: string[]
  moduleScope: string[]
  changedFilesCount: number
  confidence: number
  buildSucceeded: boolean
  testsSucceeded: boolean
  humanApproved: boolean
  discarded: boolean
  hasFailure: boolean
  createdAt: string
  freshUntil: string
}
export interface ExecutionMemoryDetail {
  summary: ExecutionMemory
  title: string
  content: string
  changedFiles: string[]
  approvalFeedback?: string | null
  failureReason?: string | null
}

export function useKnowledgeItems(kind: KnowledgeKind) {
  return useQuery({ queryKey: [kind], queryFn: async () => (await api.get<KnowledgeItem[]>(`/api/${kind}`)).data })
}

export function useSaveKnowledge(kind: KnowledgeKind) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id?: string; payload: KnowledgePayload }) =>
      id ? api.put(`/api/${kind}/${id}`, payload) : api.post(`/api/${kind}`, payload),
    onSuccess: () => client.invalidateQueries({ queryKey: [kind] }),
  })
}

export function useExecutionMemories() {
  return useQuery({ queryKey: ['execution-memories'], queryFn: async () =>
    (await api.get<ExecutionMemory[]>('/api/execution-memories', { params: { limit: 500 } })).data })
}

export function useExecutionMemory(id: string) {
  return useQuery({ queryKey: ['execution-memories', id], queryFn: async () =>
    (await api.get<ExecutionMemoryDetail>(`/api/execution-memories/${id}`)).data })
}

export function useCurateMemory() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: ({ id, action }: { id: string; action: 'approve' | 'discard' | 'restore' }) =>
      api.post(`/api/execution-memories/${id}/${action}`),
    onSuccess: () => client.invalidateQueries({ queryKey: ['execution-memories'] }),
  })
}
