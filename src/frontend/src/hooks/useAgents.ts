import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type {
  AddInstructionPayload,
  AgentDto,
  AgentPromptSectionsDto,
  AgentRenderedPromptDto,
  AssignSkillPayload,
  CreateAgentPayload,
  ReplaceAgentFieldsPayload,
  ReplaceAgentKnowledgeScopesPayload,
  ReplaceAgentOutputsPayload,
  UpdateAgentPayload,
  UpdateAgentPromptSectionPayload,
} from '../types/api'

export const agentsKey = ['agents'] as const

/** Lista os agentes especialistas (colecao agents). */
export function useAgents() {
  return useQuery({
    queryKey: [...agentsKey, 'list'],
    queryFn: async () => {
      const res = await api.get<AgentDto[]>('/api/agents')
      return res.data
    },
    staleTime: 30_000,
  })
}

/** Detalhe de um agente (instructions + skills + subAgents embutidos). */
export function useAgent(id: string | null) {
  return useQuery({
    queryKey: [...agentsKey, 'detail', id],
    queryFn: async () => {
      const res = await api.get<AgentDto>(`/api/agents/${id}`)
      return res.data
    },
    enabled: !!id,
  })
}

export function useCreateAgent() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: CreateAgentPayload) => {
      const res = await api.post<AgentDto>('/api/agents', payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

export function useUpdateAgent() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateAgentPayload }) => {
      const res = await api.put<AgentDto>(`/api/agents/${id}`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Desativa o agente (soft delete; IsActive=false). */
export function useDeactivateAgent() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const res = await api.delete<AgentDto>(`/api/agents/${id}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/**
 * Adiciona um blob de instrucao (markdown). O backend e append-only: nao ha
 * endpoint para editar/remover um blob existente — apenas acrescentar.
 */
export function useAddInstruction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: AddInstructionPayload }) => {
      const res = await api.post<AgentDto>(`/api/agents/${id}/instructions`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Atribui uma skill ao agente. */
export function useAssignSkill() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: AssignSkillPayload }) => {
      const res = await api.post<AgentDto>(`/api/agents/${id}/skills`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Remove uma habilidade ja atribuida (pelo AgentSkill.id, nao SkillId). */
export function useRemoveSkill() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, agentSkillId }: { id: string; agentSkillId: string }) => {
      const res = await api.delete<AgentDto>(`/api/agents/${id}/skills/${agentSkillId}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Remove um trecho de instrucao (usar pra apagar erro recem-criado). */
export function useRemoveInstruction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, instructionId }: { id: string; instructionId: string }) => {
      const res = await api.delete<AgentDto>(`/api/agents/${id}/instructions/${instructionId}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

export interface AssignToolPayload {
  toolId: string
  /** Honrado apenas para Administrador Global (RIC-97); para admin de projeto o
   * backend carimba o projeto ativo e ignora o valor enviado. */
  projectId?: string | null
}

/** Atribui uma tool do catalogo (colecao tools) ao agente. */
export function useAssignTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: AssignToolPayload }) => {
      const res = await api.post<AgentDto>(`/api/agents/${id}/tools`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

export function useRemoveTool() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, toolId }: { id: string; toolId: string }) => {
      const res = await api.delete<AgentDto>(`/api/agents/${id}/tools/${toolId}`)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Substitui (PUT) os artefatos de saida declarados do agente (RIC-73). */
export function useReplaceAgentOutputs() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: ReplaceAgentOutputsPayload }) => {
      const res = await api.put<AgentDto>(`/api/agents/${id}/outputs`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Substitui (PUT) o contrato de campos estruturados do agente. */
export function useReplaceAgentFields() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: ReplaceAgentFieldsPayload }) => {
      const res = await api.put<AgentDto>(`/api/agents/${id}/fields`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/** Substitui (PUT) os escopos de conhecimento do agente (RIC-73). */
export function useReplaceAgentKnowledgeScopes() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: ReplaceAgentKnowledgeScopesPayload }) => {
      const res = await api.put<AgentDto>(`/api/agents/${id}/knowledge-scopes`, payload)
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}

/**
 * Secoes da forma de prompt com o dado atual do agente (RIC-213). `usesForm`
 * false = agente ainda no formato antigo; a tela avisa em vez de editar.
 */
export function useAgentPromptSections(id: string | null) {
  return useQuery({
    queryKey: [...agentsKey, 'prompt-sections', id],
    queryFn: async () => {
      const res = await api.get<AgentPromptSectionsDto>(`/api/agents/${id}/prompt-sections`)
      return res.data
    },
    enabled: !!id,
  })
}

/** Preview do texto final montado pela forma + dados do agente (RIC-213). */
export function useAgentRenderedPrompt(id: string | null) {
  return useQuery({
    queryKey: [...agentsKey, 'rendered-prompt', id],
    queryFn: async () => {
      const res = await api.get<AgentRenderedPromptDto>(`/api/agents/${id}/rendered-prompt`)
      return res.data
    },
    enabled: !!id,
  })
}

/** Grava UMA secao dos dados do agente e devolve a lista de secoes atualizada. */
export function useUpdateAgentPromptSection() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({
      id,
      sectionKey,
      payload,
    }: { id: string; sectionKey: string; payload: UpdateAgentPromptSectionPayload }) => {
      const res = await api.put<AgentPromptSectionsDto>(
        `/api/agents/${id}/prompt-sections/${encodeURIComponent(sectionKey)}`,
        payload,
      )
      return res.data
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: agentsKey }),
  })
}
