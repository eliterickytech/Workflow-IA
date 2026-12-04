import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { SkillDto } from '../types/api'

// ESkillCategory (backend) <-> metadados de UI. O backend serializa a categoria
// como NUMERO; o filtro ?category= aceita o NOME (Enum.TryParse).
export interface SkillCategoryMeta {
  value: number
  code: string
  label: string
  color: string
  icon: string
}

export const SKILL_CATEGORIES: SkillCategoryMeta[] = [
  { value: 1, code: 'VCS', label: 'Controle de Versão', color: '#8a2be2', icon: 'fa-code-branch' },
  { value: 2, code: 'Knowledge', label: 'Conhecimento', color: '#2560e0', icon: 'fa-book' },
  { value: 3, code: 'CodeExecution', label: 'Execução de Código', color: '#3fa037', icon: 'fa-terminal' },
  { value: 4, code: 'Database', label: 'Banco de Dados', color: '#b8860b', icon: 'fa-database' },
  { value: 5, code: 'DevOps', label: 'DevOps', color: '#dd0031', icon: 'fa-infinity' },
  { value: 6, code: 'Documentation', label: 'Documentação', color: '#3aa0d1', icon: 'fa-file-lines' },
]

/** Resolve a categoria (numero do backend, ou nome legado) para os metadados. */
export function skillCategory(c: number | string | null | undefined): SkillCategoryMeta {
  if (typeof c === 'number') return SKILL_CATEGORIES.find((x) => x.value === c) ?? fallbackCategory(c)
  if (typeof c === 'string') {
    const byCode = SKILL_CATEGORIES.find((x) => x.code.toLowerCase() === c.toLowerCase())
    if (byCode) return byCode
    const n = Number(c)
    if (!Number.isNaN(n)) return SKILL_CATEGORIES.find((x) => x.value === n) ?? fallbackCategory(c)
  }
  return fallbackCategory(c)
}

function fallbackCategory(c: unknown): SkillCategoryMeta {
  return { value: 0, code: String(c ?? ''), label: String(c ?? '—'), color: '#8893a5', icon: 'fa-bolt' }
}

export interface SkillParameterPayload {
  name: string
  type: string
  required: boolean
  defaultValue?: string | null
  description?: string | null
}

export interface CreateSkillPayload {
  name: string
  displayName?: string | null
  description: string
  category: number
  content?: string | null
  parameters?: SkillParameterPayload[]
  /** RIC-201: `namespace:valor` (ex.: `tracker:jira`). Vazio = universal. */
  requires?: string[]
  /** RIC-281: projeto dono. Null = compartilhado (so o Administrador Global escolhe). */
  projectId?: string | null
}

export interface UpdateSkillPayload {
  name: string
  displayName?: string | null
  description: string
  category: number
  content?: string | null
  isActive?: boolean
  /** null/undefined = nao mexer; lista (mesmo vazia) = substituir todos. */
  parameters?: SkillParameterPayload[]
  /** null/undefined = nao mexer; lista (mesmo vazia) = substituir todos. */
  requires?: string[]
  /** RIC-281: quando true, move a skill para `projectId` (null = compartilhado). So Administrador Global. */
  reassignProject?: boolean
  projectId?: string | null
}

/**
 * Catalogo de skills (colecao skills). Sem `category` traz as ativas; com
 * `category` (nome do enum, ex.: 'VCS') filtra por categoria. Usado tambem para
 * resolver skillId -> nome nos chips de agentes.
 */
export function useSkills(category?: string) {
  const params: Record<string, string> = {}
  if (category) params.category = category
  return useQuery({
    queryKey: ['skills', category ?? 'all'],
    queryFn: async () => {
      const res = await api.get<SkillDto[]>('/api/skills', { params })
      return res.data
    },
    staleTime: 5 * 60_000,
  })
}

export function useCreateSkill() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (p: CreateSkillPayload) => (await api.post<SkillDto>('/api/skills', p)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['skills'] }) },
  })
}

export function useUpdateSkill() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, payload }: { id: string; payload: UpdateSkillPayload }) =>
      (await api.put<SkillDto>(`/api/skills/${id}`, payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['skills'] }) },
  })
}

export function useDeleteSkill() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => { await api.delete(`/api/skills/${id}`) },
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['skills'] }) },
  })
}
