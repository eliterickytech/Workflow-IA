import { PoButton, PoInput, PoSelect, PoTextarea, PoBreadcrumb, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
// AgentEditor — wizard de 4 passos para cadastro/edicao de agentes.
//   Passo 1: Definicoes (nome, nome de exibicao, descricao)
//   Passo 2: Instrucoes (blobs markdown) — com excluir
//   Passo 3: Habilidades (skills do catalogo)
//   Passo 4: Ferramentas (catalogo standalone `tools`)
// Role / Modelo LLM / temperatura / maxTokens removidos do modelo (M106).
import { useMemo, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useAddInstruction,
  useAgentPromptSections,
  useAgentRenderedPrompt,
  useAssignSkill,
  useAssignTool,
  useCreateAgent,
  useDeactivateAgent,
  useRemoveInstruction,
  useRemoveSkill,
  useRemoveTool,
  useReplaceAgentKnowledgeScopes,
  useReplaceAgentFields,
  useReplaceAgentOutputs,
  useUpdateAgent,
  useUpdateAgentPromptSection,
} from '../../hooks/useAgents'
import { useProjects } from '../../hooks/useProjects'
import { useSkills } from '../../hooks/useSkills'
import { useTools } from '../../hooks/useTools'
import { useAuth } from '../../lib/auth'
import type { AgentDto, AgentFieldSpecDto, AgentOutputDto, ProjectDto } from '../../types/api'
import { AGENT_FIELD_TYPES } from '../../types/api'
import { agentDisplay } from './agentDisplay'

function mdToHtml(md: string): string {
  const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
  const lines = md.split('\n')
  let html = ''
  let inList = false
  for (const raw of lines) {
    let l = esc(raw)
    l = l.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>').replace(/`(.+?)`/g, '<code>$1</code>')
    if (/^### /.test(l)) { if (inList) { html += '</ul>'; inList = false } html += `<h4>${l.slice(4)}</h4>` }
    else if (/^## /.test(l)) { if (inList) { html += '</ul>'; inList = false } html += `<h3>${l.slice(3)}</h3>` }
    else if (/^# /.test(l)) { if (inList) { html += '</ul>'; inList = false } html += `<h2>${l.slice(2)}</h2>` }
    else if (/^---/.test(l)) { html += '<hr/>' }
    else if (/^[-*] /.test(l)) { if (!inList) { html += '<ul>'; inList = true } html += `<li>${l.slice(2)}</li>` }
    else if (l.trim() === '') { if (inList) { html += '</ul>'; inList = false } }
    else { if (inList) { html += '</ul>'; inList = false } html += `<p>${l}</p>` }
  }
  if (inList) html += '</ul>'
  return html
}

interface Blob {
  id?: string       // id do AgentInstruction quando ja persistido
  name: string      // category
  body: string      // content
  order: number
  isNew: boolean
  /** Projeto dono do bloco (RIC-97). Null = template compartilhado. */
  projectId?: string | null
}

const STEPS: Array<{ key: string; label: string; icon: string }> = [
  { key: 'def',       label: 'Definições',        icon: 'fa-id-card' },
  { key: 'inst',      label: 'Instruções',        icon: 'fa-file-code' },
  { key: 'sections',  label: 'Instrução por seção', icon: 'fa-shapes' },
  { key: 'guard',     label: 'Guardrails',        icon: 'fa-shield-halved' },
  { key: 'skills',    label: 'Habilidades',       icon: 'fa-bolt' },
  { key: 'tools',     label: 'Ferramentas',       icon: 'fa-screwdriver-wrench' },
  { key: 'outputs',   label: 'Artefatos de saída', icon: 'fa-file-export' },
  { key: 'fields',    label: 'Campos estruturados', icon: 'fa-diagram-project' },
  { key: 'knowledge', label: 'Conhecimento',      icon: 'fa-book' },
]

/** Categorias de blob exibidas na aba Guardrails (comparacao case-insensitive). */
const GUARDRAIL_CATEGORIES: string[] = ['global-guardrails', 'guardrails', 'project-guardrails']

const isGuardrailCategory = (category: string): boolean =>
  GUARDRAIL_CATEGORIES.includes(category.trim().toLowerCase())

const SHARED_BLOB_DELETE_HINT = 'Trecho do template compartilhado - somente Administrador Global'

const apiErrorMessage = (e: unknown, fallback: string): string => {
  const err = e as { response?: { data?: { detail?: string; title?: string; message?: string } } }
  return err.response?.data?.message ?? err.response?.data?.detail ?? err.response?.data?.title ?? fallback
}

// Escopos de conhecimento bem-conhecidos (quick-add). Campo aberto permite outros.
const KNOWN_SCOPES = ['business_rules', 'activity_outputs']

// Tipos de artefato mais comuns (sugestao no datalist).
const OUTPUT_TYPES = ['documentation', 'code', 'template', 'test_code', 'bdd_scenarios', 'diagrams']

/** Variantes de workflow para o contrato de saida por variante (RIC-101). Vazio = todas. */
const WORKFLOW_VARIANTS = [
  { key: 'basic', short: 'B', label: 'Workflow Basic' },
  { key: 'middle', short: 'M', label: 'Workflow Middle' },
  { key: 'sdd_simple', short: 'S', label: 'Workflow SDD Simple' },
] as const

/** Miolo compartilhado das abas Instruções e Guardrails (RIC-97): lista de
 * trechos a esquerda + editor/preview a direita, filtrado por categoria. Os
 * indices manipulados sao sempre os GLOBAIS do array `blobs` do editor. */
function InstructionBlobsPanel({
  blobs,
  categoryFilter,
  activeIndex,
  onSelect,
  onAdd,
  onRename,
  onChangeBody,
  onChangeProjectId,
  onDelete,
  deletePending,
  isGlobalAdmin,
  projects,
  resolveProjectName,
  emptyHint,
}: {
  blobs: Blob[]
  categoryFilter: (b: Blob) => boolean
  activeIndex: number
  onSelect: (globalIndex: number) => void
  onAdd: () => void
  onRename: (globalIndex: number, value: string) => void
  onChangeBody: (globalIndex: number, value: string) => void
  onChangeProjectId: (globalIndex: number, value: string | null) => void
  onDelete: (globalIndex: number) => void
  deletePending: boolean
  isGlobalAdmin: boolean
  projects: ProjectDto[]
  resolveProjectName: (projectId: string) => string
  emptyHint: string
}) {
  const entries = blobs
    .map((blob, index) => ({ blob, index }))
    .filter((e) => categoryFilter(e.blob))
  const active = entries.find((e) => e.index === activeIndex) ?? entries[0] ?? null
  const deleteLocked =
    active != null && !active.blob.isNew && !!active.blob.id && active.blob.projectId == null && !isGlobalAdmin
  return (
    <div className="md-editor agent-blobs-editor">
      <div className="md-blobs">
        <div className="md-blobs-head">
          Trechos <PoButton className="md-add" onClick={onAdd} title="Adicionar trecho"><i className="fa-solid fa-plus"></i></PoButton>
        </div>
        {entries.map(({ blob, index }) => (
          <div key={index} className={`md-blob${active?.index === index ? ' active' : ''}`} onClick={() => onSelect(index)}>
            <i className="fa-solid fa-grip-vertical md-grip"></i>
            <i className="fa-regular fa-file-lines"></i>
            <span className="md-blob-name" title={blob.name}>{blob.name}</span>
            {blob.isNew && !blob.id && <span className="ver-chip" style={{ marginLeft: 'auto' }}>novo</span>}
            {!blob.isNew && !!blob.id && (
              <span
                className="ver-chip"
                style={{ marginLeft: 'auto' }}
                title={blob.projectId == null ? 'Trecho do template compartilhado' : 'Trecho deste projeto'}
              >
                {blob.projectId == null ? 'Template compartilhado' : resolveProjectName(blob.projectId)}
              </span>
            )}
          </div>
        ))}
        {entries.length === 0 && <div className="empty-state" style={{ padding: 18 }}>Nenhum trecho</div>}
      </div>
      {active ? (
        <div className="md-pane">
          <div className="md-col">
            <div className="md-col-head u-row u-items-center u-gap-6">
              <i className="fa-solid fa-pen"></i>
              <PoInput
                className="ctl mono"
                style={{ height: 22, padding: '0 6px', marginLeft: 6, minWidth: 0, maxWidth: '100%', flex: '1 1 240px' }}
                value={active.blob.name}
                onChange={(e) => onRename(active.index, e.target.value)}
                disabled={!active.blob.isNew || !!active.blob.id}
                title={active.blob.isNew ? 'Nome (categoria) do trecho' : 'Trecho existente — somente leitura'}
              />
              {isGlobalAdmin && active.blob.isNew && !active.blob.id && (
                <PoSelect
                  className="ctl"
                  style={{ height: 22, padding: '0 6px', width: 200 }}
                  value={active.blob.projectId ?? ''}
                  onChange={(e) => onChangeProjectId(active.index, e.target.value || null)}
                  title="Escopo do novo trecho: template compartilhado ou projeto específico"
                >
                  <option value="">Compartilhado (template)</option>
                  {projects.map((p) => (
                    <option key={p.id} value={p.id}>{p.name}</option>
                  ))}
                </PoSelect>
              )}
              <PoButton
                type="button"
                className="btn-mini ghost xs u-t-failed u-ml-auto"
                onClick={() => onDelete(active.index)}
                title={deleteLocked ? SHARED_BLOB_DELETE_HINT : 'Excluir trecho (use para apagar erros recém-criados)'}
                disabled={deletePending || deleteLocked}
              >
                <i className="fa-solid fa-trash"></i> Excluir trecho
              </PoButton>
            </div>
            <PoTextarea
              className="md-input mono"
              value={active.blob.body}
              onChange={(e) => onChangeBody(active.index, e.target.value)}
              spellCheck={false}
              readOnly={!active.blob.isNew && !!active.blob.id}
            />
          </div>
          <div className="md-col">
            <div className="md-col-head"><i className="fa-solid fa-eye"></i> Pré-visualização</div>
            <div className="md-preview" dangerouslySetInnerHTML={{ __html: mdToHtml(active.blob.body) }}></div>
          </div>
        </div>
      ) : (
        <div className="empty-state"><i className="fa-solid fa-file-code"></i> {emptyHint}</div>
      )}
    </div>
  )
}

/** Edicao da instrucao do agente POR SECAO da forma de prompt (RIC-213). A
 * estrutura (quais secoes existem, em que ordem, qual e a dica de preenchimento)
 * vem da FORMA; aqui so se edita o DADO de cada slot. Grava uma secao por vez —
 * ao sair do campo ou pelo botao — para que duas edicoes na mesma tela nao se
 * sobrescrevam por inteiro. */
function PromptSectionsPanel({ agentId, readOnly }: { agentId: string; readOnly: boolean }) {
  const { data, isLoading, isError } = useAgentPromptSections(agentId)
  const { data: preview } = useAgentRenderedPrompt(agentId)
  const updateSection = useUpdateAgentPromptSection()
  const toast = useToast()

  // Rascunhos por chave de secao. Ausencia = campo em sincronia com o servidor;
  // por isso salvar apenas remove a chave em vez de reescrever tudo.
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const [savingKey, setSavingKey] = useState<string | null>(null)

  if (isLoading) {
    return (
      <div className="empty-state">
        <i className="fa-solid fa-circle-notch fa-spin"></i> Carregando seções…
      </div>
    )
  }

  if (isError || !data) {
    return (
      <div className="modal-warn u-fs-12">
        <i className="fa-solid fa-triangle-exclamation"></i> Não foi possível carregar as seções deste agente.
      </div>
    )
  }

  if (!data.usesForm) {
    return (
      <div className="modal-warn u-fs-12">
        <i className="fa-solid fa-circle-info"></i> Este agente ainda usa o formato antigo (texto único de
        instrução) e por isso não oferece edição por seção. Edite o conteúdo na aba <b>Instruções</b>.
      </div>
    )
  }

  const resolveValue = (key: string, content: string) => drafts[key] ?? content
  const isDirty = (key: string, content: string) => drafts[key] !== undefined && drafts[key] !== content

  const clearDraft = (key: string) =>
    setDrafts((d) => {
      const next = { ...d }
      delete next[key]
      return next
    })

  const saveSection = async (key: string, content: string) => {
    if (readOnly || !isDirty(key, content)) return
    setSavingKey(key)
    try {
      await updateSection.mutateAsync({ id: agentId, sectionKey: key, payload: { content: drafts[key] } })
      clearDraft(key)
      toast.success('Seção salva', `A seção "${key}" foi atualizada.`)
    } catch (e) {
      toast.error('Falha ao salvar seção', apiErrorMessage(e, 'Tente novamente em instantes.'))
    } finally {
      setSavingKey(null)
    }
  }

  return (
    <div>
      <div className="u-row u-items-center u-gap-6 u-fs-12 muted" style={{ marginBottom: 12 }}>
        <i className="fa-solid fa-shapes"></i>
        Forma <b className="mono">{data.formName}</b> versão <b className="mono">{data.formVersion}</b> ·
        {' '}a estrutura das seções vem da forma; aqui você preenche o conteúdo deste agente.
      </div>

      {readOnly && (
        <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
          <i className="fa-solid fa-circle-info"></i> Agente do catálogo compartilhado — seções editáveis
          apenas pelo Administrador Global.
        </div>
      )}

      <div className="u-grid-2 u-gap-12 prompt-sections-grid">
        <div className="u-col u-gap-12">
          {data.sections.map((section) => {
            const value = resolveValue(section.key, section.content)
            const dirty = isDirty(section.key, section.content)
            const locked = readOnly || !section.isSlot
            return (
              <div key={section.key} className="md-col prompt-section-card">
                <div className="md-col-head u-row u-items-center u-gap-6">
                  <span className="mono">#{section.key}</span>
                  {!section.isSlot && (
                    <span className="ver-chip" title="Seção fixa da forma — o mesmo texto para todos os agentes">
                      fixa
                    </span>
                  )}
                  {dirty && <span className="ver-chip" title="Alteração ainda não salva">não salvo</span>}
                  {section.isSlot && (
                    <PoButton
                      type="button"
                      className="btn-mini ghost xs u-ml-auto"
                      onClick={() => void saveSection(section.key, section.content)}
                      disabled={locked || !dirty || savingKey === section.key}
                      title={locked ? 'Seção somente leitura' : 'Salvar esta seção'}
                    >
                      {savingKey === section.key
                        ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                        : <><i className="fa-solid fa-check"></i> Salvar seção</>}
                    </PoButton>
                  )}
                </div>
                {section.isSlot ? (
                  <PoTextarea
                    className="md-input mono u-resize-y"
                    style={{ minHeight: 110 }}
                    value={value}
                    placeholder={section.template}
                    spellCheck={false}
                    readOnly={locked}
                    onChange={(e) => setDrafts((d) => ({ ...d, [section.key]: e.target.value }))}
                    onBlur={() => void saveSection(section.key, section.content)}
                  />
                ) : (
                  <div className="md-preview u-pre-wrap u-fs-12 muted">{section.template}</div>
                )}
              </div>
            )
          })}
          {data.sections.length === 0 && (
            <div className="empty-state"><i className="fa-solid fa-shapes"></i> A forma não tem seções</div>
          )}
        </div>

        <div className="md-col prompt-section-card">
          <div className="md-col-head"><i className="fa-solid fa-eye"></i> Prompt renderizado</div>
          <div className="md-preview u-pre-wrap mono u-fs-12">
            {preview?.renderedPrompt?.trim()
              ? preview.renderedPrompt
              : <span className="muted u-italic">Nenhuma seção preenchida ainda.</span>}
          </div>
        </div>
      </div>

      <div className="panel-mini-foot">
        <i className="fa-solid fa-circle-info"></i> Cada seção é salva sozinha via{' '}
        <code>PUT /api/agents/{'{id}'}/prompt-sections/{'{secao}'}</code> ao sair do campo ou no botão.
      </div>
    </div>
  )
}

export function AgentEditor({
  source,
  mode,
  onBack,
}: {
  source: AgentDto | null
  mode: 'edit' | 'new'
  onBack: () => void
}) {
  const isNew = mode === 'new'
  const { isGlobalAdmin } = useAuth()
  const { data: skills } = useSkills()
  const { data: tools } = useTools()
  const { data: projects } = useProjects()
  const createAgent = useCreateAgent()
  const updateAgent = useUpdateAgent()
  const addInstruction = useAddInstruction()
  const removeInstruction = useRemoveInstruction()
  const assignSkill = useAssignSkill()
  const removeSkill = useRemoveSkill()
  const assignTool = useAssignTool()
  const removeTool = useRemoveTool()
  const replaceOutputs = useReplaceAgentOutputs()
  const replaceFields = useReplaceAgentFields()
  const replaceKnowledge = useReplaceAgentKnowledgeScopes()
  const deactivate = useDeactivateAgent()
  const confirm = useConfirm()
  const toast = useToast()

  const [stepIdx, setStepIdx] = useState(0)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [agentId, setAgentId] = useState<string>(source?.id ?? '')

  /** Agente do catalogo compartilhado sendo editado por quem NAO e Administrador
   * Global (RIC-97): definicoes/artefatos/conhecimento ficam somente leitura. */
  const sharedLock = !isNew && !!source && source.projectId == null && !isGlobalAdmin

  const activeProjects = useMemo(() => (projects ?? []).filter((p) => p.isActive), [projects])

  const projectNameById = useMemo(() => {
    const m = new Map<string, string>()
    projects?.forEach((p) => m.set(p.id, p.name))
    return m
  }, [projects])

  const resolveProjectName = (projectId: string) => projectNameById.get(projectId) ?? 'Projeto'

  // --- form (Definicoes) ---
  const [name, setName] = useState(source?.name ?? '')
  const [displayName, setDisplayName] = useState(source?.displayName ?? '')
  const [description, setDescription] = useState(source?.description ?? '')

  // --- instrucoes (blobs) ---
  const initialBlobs: Blob[] = useMemo(
    () =>
      (source?.instructions ?? [])
        .slice()
        .sort((a, b) => a.order - b.order)
        .map((i) => ({ id: i.id, name: i.category, body: i.content, order: i.order, isNew: isNew, projectId: i.projectId ?? null })),
    [source, isNew],
  )
  const [blobs, setBlobs] = useState<Blob[]>(initialBlobs)
  const [activeBlob, setActiveBlob] = useState(0)

  // --- skills ---
  const originalSkillIds = useMemo(
    () => new Set((isNew ? [] : source?.skills ?? []).map((s) => s.skillId)),
    [source, isNew],
  )
  const [selected, setSelected] = useState<Set<string>>(
    () => new Set((source?.skills ?? []).map((s) => s.skillId)),
  )

  // --- tools ---
  const [agentTools, setAgentTools] = useState<AgentDto['tools']>(source?.tools ?? [])

  // --- outputs (artefatos de saida declarados; RIC-73) ---
  const [outputs, setOutputs] = useState<AgentOutputDto[]>(source?.outputs ?? [])

  // --- campos estruturados lidos pelas condicoes do grafo ---
  const [fields, setFields] = useState<AgentFieldSpecDto[]>(source?.fields ?? [])

  // --- knowledge scopes (RIC-73) ---
  const [scopes, setScopes] = useState<string[]>(source?.knowledgeScopes ?? [])
  const [scopeDraft, setScopeDraft] = useState('')

  // Ressincroniza o estado editavel derivado de `source` quando ele muda de
  // referencia (troca de agente, ou AgentDto atualizado apos salvar). Ajuste de
  // estado no render — evita o anti-padrao effect+setState (React docs).
  const [syncedSource, setSyncedSource] = useState(source)
  if (source !== syncedSource) {
    setSyncedSource(source)
    setAgentTools(source?.tools ?? [])
    setOutputs(source?.outputs ?? [])
    setFields(source?.fields ?? [])
    setScopes(source?.knowledgeScopes ?? [])
  }

  const addField = () =>
    setFields((fs) => [...fs, { name: '', type: 'List', required: true, allowedValues: [], description: '' }])

  const updateField = (idx: number, patch: Partial<AgentFieldSpecDto>) =>
    setFields((fs) => fs.map((f, i) => (i === idx ? { ...f, ...patch } : f)))

  const removeField = (idx: number) =>
    setFields((fs) => fs.filter((_, i) => i !== idx))

  const addOutput = () =>
    setOutputs((os) => [...os, { name: '', type: 'documentation', required: true, description: '' }])

  const updateOutput = (idx: number, patch: Partial<AgentOutputDto>) =>
    setOutputs((os) => os.map((o, i) => (i === idx ? { ...o, ...patch } : o)))

  const removeOutput = (idx: number) =>
    setOutputs((os) => os.filter((_, i) => i !== idx))

  const toggleOutputVariant = (idx: number, variant: string) =>
    setOutputs((os) => os.map((o, i) => {
      if (i !== idx) return o
      const current = o.workflowVariants ?? []
      const next = current.includes(variant)
        ? current.filter((v) => v !== variant)
        : [...current, variant]
      return { ...o, workflowVariants: next }
    }))

  const addScope = (raw: string) => {
    const v = raw.trim()
    if (!v) return
    setScopes((s) => (s.some((x) => x.toLowerCase() === v.toLowerCase()) ? s : [...s, v]))
    setScopeDraft('')
  }

  const removeScope = (value: string) =>
    setScopes((s) => s.filter((x) => x !== value))

  // Catalogo de tools (id -> rotulo) para exibir as ferramentas atribuidas.
  const toolLabel = useMemo(() => {
    const m = new Map<string, string>()
    tools?.forEach((t) => m.set(t.id, t.displayName || t.name))
    return m
  }, [tools])

  const { short, color } = agentDisplay(name || 'Novo')
  const heading = isNew ? 'Novo agente' : source?.displayName || source?.name || name
  const stepKey = STEPS[stepIdx].key

  const updateBlob = (idx: number, v: string) =>
    setBlobs((bs) => bs.map((b, i) => (i === idx ? { ...b, body: v } : b)))

  const addBlob = (category: string) => {
    setBlobs((bs) => {
      const order = bs.length ? Math.max(...bs.map((b) => b.order)) + 1 : 0
      const next = [...bs, { name: category, body: '# Novo trecho\n', order, isNew: true, projectId: null }]
      setActiveBlob(next.length - 1)
      return next
    })
  }

  const renameBlob = (idx: number, v: string) =>
    setBlobs((bs) => bs.map((b, i) => (i === idx ? { ...b, name: v } : b)))

  const setBlobProjectId = (idx: number, v: string | null) =>
    setBlobs((bs) => bs.map((b, i) => (i === idx ? { ...b, projectId: v } : b)))

  const deleteBlob = async (idx: number) => {
    const b = blobs[idx]
    if (!b) return
    if (!b.isNew && !!b.id && b.projectId == null && !isGlobalAdmin) {
      toast.error('Ação não permitida', SHARED_BLOB_DELETE_HINT)
      return
    }
    const ok = await confirm({
      title: 'Excluir trecho?',
      message: <>O trecho <b>{b.name}</b> será excluído. Esta ação não pode ser desfeita.</>,
      confirmLabel: 'Excluir',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    if (b.id && !b.isNew && agentId) {
      try {
        await removeInstruction.mutateAsync({ id: agentId, instructionId: b.id })
        toast.success('Trecho excluído', `"${b.name}" foi removido das instruções.`)
      } catch (e) {
        toast.error('Falha ao excluir', apiErrorMessage(e, 'Tente novamente em instantes.'))
        return
      }
    }
    setBlobs((bs) => {
      const next = bs.filter((_, i) => i !== idx)
      setActiveBlob(Math.max(0, Math.min(idx, next.length - 1)))
      return next
    })
  }

  const toggleSkill = async (skillId: string) => {
    const wasSelected = selected.has(skillId)
    const wasOriginal = originalSkillIds.has(skillId)

    if (wasSelected && wasOriginal && agentId && source) {
      // Skill ja persistida — remover via API.
      const sk = source.skills.find((s) => s.skillId === skillId)
      if (!sk) return
      if (sk.projectId == null && !isGlobalAdmin) {
        toast.error('Ação não permitida', 'Skill do template - somente Administrador Global')
        return
      }
      const skillName = skills?.find((s) => s.id === skillId)?.name ?? 'selecionada'
      const ok = await confirm({
        title: 'Remover habilidade?',
        message: <>A habilidade <b>{skillName}</b> será removida do agente. Deseja continuar?</>,
        confirmLabel: 'Remover',
        cancelLabel: 'Cancelar',
        tone: 'danger',
      })
      if (!ok) return
      try {
        await removeSkill.mutateAsync({ id: agentId, agentSkillId: sk.id })
        setSelected((s) => { const n = new Set(s); n.delete(skillId); return n })
        toast.success('Habilidade removida', `"${skillName}" não faz mais parte do agente.`)
      } catch (e) {
        toast.error('Falha ao remover', apiErrorMessage(e, 'Tente novamente em instantes.'))
      }
      return
    }
    setSelected((s) => {
      const n = new Set(s)
      if (n.has(skillId)) n.delete(skillId)
      else n.add(skillId)
      return n
    })
  }

  const handleAssignTool = async (toolId: string) => {
    if (!agentId) {
      setError('Salve as definicoes do agente primeiro (Passo 1) antes de atribuir ferramentas.')
      return
    }
    try {
      const updated = await assignTool.mutateAsync({
        id: agentId,
        payload: { toolId, projectId: isGlobalAdmin ? null : undefined },
      })
      setAgentTools(updated.tools ?? [])
    } catch {/* interceptor */}
  }

  const handleRemoveTool = async (agentToolId: string) => {
    if (!agentId) return
    try {
      const updated = await removeTool.mutateAsync({ id: agentId, toolId: agentToolId })
      setAgentTools(updated.tools ?? [])
    } catch {/* interceptor */}
  }

  const validateDefinitions = (): string | null => {
    if (!name.trim()) return 'Nome do agente e obrigatorio.'
    if (!description.trim()) return 'Descricao e obrigatoria.'
    return null
  }

  /** Salva os dados ja preenchidos. Pode ser chamado entre passos para criar
   *  o agente no backend assim que as definicoes ficarem prontas (necessario
   *  pra atribuir tools, ja que tools so podem ser atribuidas via API). */
  const persistAll = async (): Promise<boolean> => {
    const v = validateDefinitions()
    if (v) { setError(v); return false }
    setError(null)
    setSaving(true)
    try {
      let id = agentId
      if (!id || isNew && !agentId) {
        const created = await createAgent.mutateAsync({
          name: name.trim(),
          description: description.trim(),
          displayName: displayName.trim() || undefined,
        })
        id = created.id
        setAgentId(id)
      } else if (!sharedLock) {
        await updateAgent.mutateAsync({
          id, payload: {
            name: name.trim(),
            description: description.trim(),
            displayName: displayName.trim() || undefined,
          },
        })
      }
      // Persistir blobs novos.
      let agentAfterInstructions: AgentDto | null = null
      for (const b of blobs.filter((b) => b.isNew && !b.id)) {
        agentAfterInstructions = await addInstruction.mutateAsync({
          id,
          payload: {
            category: b.name.trim() || 'instructions',
            content: b.body,
            order: b.order,
            projectId: isGlobalAdmin ? b.projectId ?? null : undefined,
          },
        })
      }
      if (agentAfterInstructions) {
        const persistedByKey = new Map(
          agentAfterInstructions.instructions.map((i) => [`${i.category}|${i.order}`, i]),
        )
        setBlobs((bs) =>
          bs.map((b) => {
            if (!b.isNew || b.id) return b
            const match = persistedByKey.get(`${b.name.trim() || 'instructions'}|${b.order}`)
            if (!match) return b
            return { id: match.id, name: match.category, body: match.content, order: match.order, isNew: false, projectId: match.projectId ?? null }
          }),
        )
      }
      // Atribuir skills recem-selecionadas.
      for (const skillId of selected) {
        if (!originalSkillIds.has(skillId)) {
          await assignSkill.mutateAsync({
            id,
            payload: { skillId, projectId: isGlobalAdmin ? null : undefined },
          })
        }
      }
      // Substituir (PUT) outputs + knowledge scopes com o estado atual (RIC-73).
      if (!sharedLock) {
        const cleanOutputs = outputs
          .map((o) => ({
            ...o,
            name: o.name.trim(),
            type: (o.type || 'documentation').trim(),
            description: o.description.trim(),
            workflowVariants: (o.workflowVariants ?? []).length > 0 ? o.workflowVariants : null,
          }))
          .filter((o) => o.name.length > 0)
        await replaceOutputs.mutateAsync({ id, payload: { outputs: cleanOutputs } })
        const cleanFields = fields
          .map((f) => ({
            ...f,
            name: f.name.trim(),
            type: f.type || 'List',
            description: f.description.trim(),
            allowedValues: f.allowedValues.map((v) => v.trim()).filter((v) => v.length > 0),
          }))
          .filter((f) => f.name.length > 0)
        await replaceFields.mutateAsync({ id, payload: { fields: cleanFields } })
        await replaceKnowledge.mutateAsync({ id, payload: { knowledgeScopes: scopes } })
      }
      return true
    } catch (e) {
      setError(apiErrorMessage(e, 'Falha ao salvar.'))
      return false
    } finally {
      setSaving(false)
    }
  }

  const handleNext = async () => {
    // Ao sair do Passo 1 pela 1a vez, criar o agente — habilita Tools no passo 4.
    if (stepIdx === 0 && !agentId) {
      const ok = await persistAll()
      if (!ok) return
    }
    setStepIdx((i) => Math.min(STEPS.length - 1, i + 1))
  }

  const handleSave = async () => {
    const ok = await persistAll()
    if (ok) toast.success('Agente salvo', 'As alterações foram salvas.')
    else toast.error('Falha ao salvar', 'Revise os dados e tente novamente.')
  }

  const handleToggleActive = async () => {
    if (isNew || !source || sharedLock) return
    if (!source.isActive) return
    const label = source.displayName || source.name
    const ok = await confirm({
      title: 'Desativar agente?',
      message: <>O agente <b>{label}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    deactivate.mutate(source.id, {
      onSuccess: () => {
        toast.success('Agente desativado', `"${label}" saiu do catálogo.`)
        onBack()
      },
      onError: () => toast.error('Falha ao desativar', 'Tente novamente em instantes.'),
    })
  }

  // Tools do catalogo que ainda nao foram atribuidas (por toolId).
  const availableTools = useMemo(() => {
    const taken = new Set((agentTools ?? []).map((t) => t.toolId))
    return (tools ?? []).filter((t) => !taken.has(t.id))
  }, [tools, agentTools])

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li><a onClick={onBack} className="u-pointer">Agentes</a></li>
          <li>{heading}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            <span className="crud-av lg" style={{ background: color }}>{short}</span> {heading}
          </h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <PoButton className="btn-mini ghost" onClick={onBack} disabled={saving}>
              <i className="fa-solid fa-arrow-left"></i> Voltar
            </PoButton>
            <PoButton className="btn-mini brand" onClick={handleSave} disabled={saving}>
              {saving
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                : <><i className="fa-solid fa-check"></i> Salvar</>}
            </PoButton>
          </div>
        </div>
      </div>

      {error && (
        <div className="modal-warn" style={{ marginBottom: 16 }}>
          <i className="fa-solid fa-triangle-exclamation"></i> {error}
        </div>
      )}

      {/* Stepper bar */}
      <div className="stepper">
        {STEPS.map((s, i) => {
          const done = i < stepIdx
          const active = i === stepIdx
          return (
            <PoButton
              key={s.key}
              className={`stepper-step${active ? ' active' : ''}${done ? ' done' : ''}`}
              onClick={() => setStepIdx(i)}
              type="button"
              disabled={i > 0 && !agentId && i > stepIdx}
              title={i > 0 && !agentId ? 'Conclua o Passo 1 (criar agente) primeiro' : s.label}
            >
              <span className="stepper-n">{done ? <i className="fa-solid fa-check"></i> : i + 1}</span>
              <span className="stepper-label"><i className={`fa-solid ${s.icon}`}></i> {s.label}</span>
            </PoButton>
          )
        })}
      </div>

      {stepKey === 'def' && (
        <Panel title="Definições do agente">
          {sharedLock && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Agente do catálogo compartilhado — definições editáveis apenas pelo Administrador Global; adicione instruções/guardrails/skills do seu projeto nas abas correspondentes.
            </div>
          )}
          <div className="form-grid">
            {!isNew && (
              <div className="fld"><label>ID</label><PoInput className="ctl mono" defaultValue={source?.id} readOnly /></div>
            )}
            <div className="fld">
              <label>Nome do agente</label>
              <PoInput
                className="ctl"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Identificador interno (ex.: ExpertDeveloper)"
                disabled={sharedLock}
              />
            </div>
            <div className="fld">
              <label>Nome de exibição</label>
              <PoInput
                className="ctl"
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="Nome exibido no portal"
                disabled={sharedLock}
              />
            </div>
            <div className="fld col-2">
              <label>Descrição</label>
              <PoInput className="ctl" value={description} placeholder="O que este agente faz no fluxo" onChange={(e) => setDescription(e.target.value)} disabled={sharedLock} />
            </div>
            {!isNew && (
              <div className="fld">
                <label>Ativo</label>
                <div
                  className={`switch${source?.isActive ? ' on' : ''}`}
                  onClick={() => void handleToggleActive()}
                  title={sharedLock
                    ? 'Agente do catálogo compartilhado — somente Administrador Global'
                    : source?.isActive ? 'Clique para desativar' : 'Reativação ainda não suportada pela API'}
                  style={{ cursor: sharedLock ? 'not-allowed' : 'pointer', opacity: sharedLock ? 0.6 : undefined }}
                >
                  <span className="knob"></span>
                </div>
              </div>
            )}
          </div>
        </Panel>
      )}

      {stepKey === 'inst' && (
        <Panel title="Instruções" sub="· trechos markdown com pré-visualização">
          <InstructionBlobsPanel
            blobs={blobs}
            categoryFilter={(b) => !isGuardrailCategory(b.name)}
            activeIndex={activeBlob}
            onSelect={setActiveBlob}
            onAdd={() => addBlob('novo-trecho.md')}
            onRename={renameBlob}
            onChangeBody={updateBlob}
            onChangeProjectId={setBlobProjectId}
            onDelete={(i) => void deleteBlob(i)}
            deletePending={removeInstruction.isPending}
            isGlobalAdmin={isGlobalAdmin}
            projects={activeProjects}
            resolveProjectName={resolveProjectName}
            emptyHint="Adicione um trecho para começar"
          />
        </Panel>
      )}

      {stepKey === 'sections' && (
        <Panel title="Instrução por seção" sub="· forma do prompt (RIC-213): você preenche os slots, a estrutura vem da forma">
          {!agentId ? (
            <div className="modal-warn u-fs-12">
              <i className="fa-solid fa-circle-info"></i> Salve as definições do Passo 1 antes de editar as seções.
            </div>
          ) : (
            <PromptSectionsPanel agentId={agentId} readOnly={sharedLock} />
          )}
        </Panel>
      )}

      {stepKey === 'guard' && (
        <Panel title="Guardrails" sub="· regras invioláveis do agente (categorias de guardrail)">
          <InstructionBlobsPanel
            blobs={blobs}
            categoryFilter={(b) => isGuardrailCategory(b.name)}
            activeIndex={activeBlob}
            onSelect={setActiveBlob}
            onAdd={() => addBlob('guardrails')}
            onRename={renameBlob}
            onChangeBody={updateBlob}
            onChangeProjectId={setBlobProjectId}
            onDelete={(i) => void deleteBlob(i)}
            deletePending={removeInstruction.isPending}
            isGlobalAdmin={isGlobalAdmin}
            projects={activeProjects}
            resolveProjectName={resolveProjectName}
            emptyHint="Adicione um guardrail para começar"
          />
        </Panel>
      )}

      {stepKey === 'skills' && (
        <Panel title="Habilidades associadas" sub="· catálogo /api/skills">
          <div className="skills-grid">
            {(skills ?? []).map((s) => {
              const on = selected.has(s.id)
              const assignment = !isNew ? source?.skills.find((x) => x.skillId === s.id) : undefined
              const templateLocked = on && !!assignment && assignment.projectId == null && !isGlobalAdmin
              return (
                <label
                  key={s.id}
                  className={`skill-pick${on ? ' on' : ''}`}
                  onClick={() => { if (!templateLocked) void toggleSkill(s.id) }}
                  title={templateLocked ? 'Skill do template - somente Administrador Global' : s.description}
                  style={{ cursor: templateLocked ? 'not-allowed' : 'pointer', opacity: templateLocked ? 0.6 : undefined }}
                >
                  <span className="skill-check">{on && <i className="fa-solid fa-check"></i>}</span>
                  {s.name}
                </label>
              )
            })}
            {!skills?.length && <div className="empty-state"><i className="fa-solid fa-bolt"></i> Nenhuma habilidade no catálogo</div>}
          </div>
          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> Clique numa habilidade já marcada para removê-la.
            {isGlobalAdmin && <> Novas habilidades serão adicionadas ao template compartilhado.</>}
          </div>
        </Panel>
      )}

      {stepKey === 'tools' && (
        <Panel title="Ferramentas" sub="· catálogo de tools que o agente pode invocar">
          {!agentId && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Salve as definições do Passo 1 antes de atribuir ferramentas.
            </div>
          )}

          <div className="form-label">Atribuídas ({(agentTools ?? []).length})</div>
          <div className="skills-grid u-mt-6">
            {(agentTools ?? []).length === 0 && (
              <small className="muted u-italic">Nenhuma ferramenta atribuída ainda.</small>
            )}
            {(agentTools ?? []).map((t) => {
              const templateLocked = !isNew && t.projectId == null && !isGlobalAdmin
              return (
                <div key={t.id} className="skill-pick on">
                  <span className="skill-check"><i className="fa-solid fa-check"></i></span>
                  <span>{toolLabel.get(t.toolId) ?? '…'}</span>
                  <PoButton
                    type="button"
                    className="btn-mini ghost xs u-t-failed u-ml-auto"
                    onClick={(e) => { e.preventDefault(); e.stopPropagation(); if (!templateLocked) handleRemoveTool(t.id) }}
                    title={templateLocked ? 'Ferramenta do template - somente Administrador Global' : 'Remover'}
                    disabled={removeTool.isPending || templateLocked}
                  >
                    <i className="fa-solid fa-trash"></i>
                  </PoButton>
                </div>
              )
            })}
          </div>

          <div className="form-label u-mt-12">Catálogo disponível</div>
          <div className="skills-grid u-mt-6">
            {availableTools.length === 0 && (
              <small className="muted u-italic">Todas as ferramentas do catálogo já estão atribuídas.</small>
            )}
            {availableTools.map((t) => (
              <PoButton
                key={t.id}
                type="button"
                className="skill-pick"
                onClick={() => handleAssignTool(t.id)}
                title={t.content}
                disabled={!agentId || assignTool.isPending}
              >
                <span className="skill-check"><i className="fa-solid fa-plus"></i></span>
                <span>{t.displayName || t.name}</span>
              </PoButton>
            ))}
          </div>

          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> Catálogo carregado de <code>GET /api/tools</code>.
            {isGlobalAdmin && <> Novas ferramentas serão adicionadas ao template compartilhado.</>}
          </div>
        </Panel>
      )}

      {stepKey === 'outputs' && (
        <Panel title="Artefatos de saída" sub="· o que este agente declara produzir (era config.json → agent_outputs)">
          {!agentId && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Salve as definições do Passo 1 antes de editar os artefatos.
            </div>
          )}
          {sharedLock && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Agente do catálogo compartilhado — artefatos editáveis apenas pelo Administrador Global.
            </div>
          )}
          <PoTable className="md-table">
            <thead>
              <tr>
                <th style={{ width: '28%' }}>Nome do artefato</th>
                <th style={{ width: '15%' }}>Tipo</th>
                <th style={{ width: 90, textAlign: 'center' }}>Obrigatório</th>
                <th>Descrição</th>
                <th style={{ width: 150, textAlign: 'center' }} title="Vazio = todas as variantes">Variantes</th>
                <th style={{ width: 44 }}></th>
              </tr>
            </thead>
            <tbody>
              {outputs.length === 0 && (
                <tr><td colSpan={6}><small className="muted u-italic">Nenhum artefato declarado ainda.</small></td></tr>
              )}
              {outputs.map((o, i) => (
                <tr key={i}>
                  <td>
                    <PoInput
                      className="ctl mono"
                      value={o.name}
                      placeholder="ex.: 03-arquitetura.md"
                      onChange={(e) => updateOutput(i, { name: e.target.value })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td>
                    <PoInput
                      className="ctl"
                      list="agent-output-types"
                      value={o.type}
                      onChange={(e) => updateOutput(i, { type: e.target.value })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <PoCheckbox
                      type="checkbox"
                      checked={o.required}
                      onChange={(e) => updateOutput(i, { required: e.target.checked })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td>
                    <PoInput
                      className="ctl"
                      value={o.description}
                      placeholder="Para que serve este artefato"
                      onChange={(e) => updateOutput(i, { description: e.target.value })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <div className="u-row u-gap-6 u-justify-center">
                      {WORKFLOW_VARIANTS.map((v) => {
                        const on = (o.workflowVariants ?? []).includes(v.key)
                        return (
                          <label key={v.key} className="u-fs-11 u-row u-items-center u-gap-2" title={v.label}>
                            <PoCheckbox
                              type="checkbox"
                              checked={on}
                              onChange={() => toggleOutputVariant(i, v.key)}
                              disabled={sharedLock}
                            />
                            {v.short}
                          </label>
                        )
                      })}
                    </div>
                    {(o.workflowVariants ?? []).length === 0 && (
                      <small className="muted u-fs-10 block">todas</small>
                    )}
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <PoButton
                      type="button"
                      className="btn-mini ghost xs u-t-failed"
                      onClick={() => removeOutput(i)}
                      title={sharedLock ? 'Agente compartilhado — somente Administrador Global' : 'Remover artefato'}
                      disabled={sharedLock}
                    >
                      <i className="fa-solid fa-trash"></i>
                    </PoButton>
                  </td>
                </tr>
              ))}
            </tbody>
          </PoTable>
          <datalist id="agent-output-types">
            {OUTPUT_TYPES.map((t) => <option key={t} value={t} />)}
          </datalist>
          <div className="u-mt-10">
            <PoButton type="button" className="btn-mini ghost" onClick={addOutput} disabled={sharedLock}>
              <i className="fa-solid fa-plus"></i> Adicionar artefato
            </PoButton>
          </div>
          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> Salvo via <code>PUT /api/agents/{'{id}'}/outputs</code> ao concluir.
          </div>
        </Panel>
      )}

      {stepKey === 'fields' && (
        <Panel title="Campos estruturados" sub="· o que as condições do fluxo leem para decidir o próximo passo">
          {!agentId && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Salve as definições do Passo 1 antes de editar os campos.
            </div>
          )}
          {sharedLock && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Agente do catálogo compartilhado — campos editáveis apenas pelo Administrador Global.
            </div>
          )}
          <div className="u-fs-12 muted" style={{ marginBottom: 12 }}>
            Diferente dos artefatos de saída (que declaram <b>arquivos</b>), estes são <b>valores</b> que o
            agente emite num bloco <code>step-fields</code> e que as arestas do workflow consultam para
            bifurcar. Sem contrato declarado, o agente executa normalmente e o fluxo segue o caminho padrão.
          </div>
          <PoTable className="md-table">
            <thead>
              <tr>
                <th style={{ width: '22%' }}>Nome do campo</th>
                <th style={{ width: '14%' }}>Tipo</th>
                <th style={{ width: 90, textAlign: 'center' }}>Obrigatório</th>
                <th style={{ width: '26%' }}>Valores aceitos</th>
                <th>Descrição</th>
                <th style={{ width: 44 }}></th>
              </tr>
            </thead>
            <tbody>
              {fields.length === 0 && (
                <tr><td colSpan={6}><small className="muted u-italic">Nenhum campo declarado ainda.</small></td></tr>
              )}
              {fields.map((f, i) => (
                <tr key={i}>
                  <td>
                    <PoInput
                      className="ctl mono"
                      value={f.name}
                      placeholder="ex.: scope"
                      onChange={(e) => updateField(i, { name: e.target.value })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td>
                    <PoSelect
                      className="ctl"
                      value={f.type}
                      onChange={(e) => updateField(i, { type: e.target.value })}
                      disabled={sharedLock}
                    >
                      {AGENT_FIELD_TYPES.map((t) => (
                        <option key={t} value={t}>{t === 'List' ? 'Lista' : 'Texto'}</option>
                      ))}
                    </PoSelect>
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <PoCheckbox
                      type="checkbox"
                      checked={f.required}
                      onChange={(e) => updateField(i, { required: e.target.checked })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td>
                    <PoInput
                      className="ctl mono"
                      value={f.allowedValues.join(', ')}
                      placeholder="backend, frontend (vazio = livre)"
                      onChange={(e) => updateField(i, { allowedValues: e.target.value.split(',').map((v) => v.trim()) })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td>
                    <PoInput
                      className="ctl"
                      value={f.description}
                      placeholder="O que o agente deve considerar ao preencher"
                      onChange={(e) => updateField(i, { description: e.target.value })}
                      disabled={sharedLock}
                    />
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <PoButton
                      type="button"
                      className="btn-mini ghost xs u-t-failed"
                      onClick={() => removeField(i)}
                      title={sharedLock ? 'Agente compartilhado — somente Administrador Global' : 'Remover campo'}
                      disabled={sharedLock}
                    >
                      <i className="fa-solid fa-trash"></i>
                    </PoButton>
                  </td>
                </tr>
              ))}
            </tbody>
          </PoTable>
          <div className="u-mt-10">
            <PoButton type="button" className="btn-mini ghost" onClick={addField} disabled={sharedLock}>
              <i className="fa-solid fa-plus"></i> Adicionar campo
            </PoButton>
          </div>
          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> Salvo via <code>PUT /api/agents/{'{id}'}/fields</code> ao concluir.
          </div>
        </Panel>
      )}

      {stepKey === 'knowledge' && (
        <Panel title="Conhecimento" sub="· escopos de conhecimento consultados pelo agente (era config.json → knowledge.by_agent)">
          {!agentId && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Salve as definições do Passo 1 antes de editar os escopos.
            </div>
          )}
          {sharedLock && (
            <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
              <i className="fa-solid fa-circle-info"></i> Agente do catálogo compartilhado — escopos editáveis apenas pelo Administrador Global.
            </div>
          )}
          <div className="form-label">Escopos atribuídos ({scopes.length})</div>
          <div className="skills-grid u-mt-6">
            {scopes.length === 0 && (
              <small className="muted u-italic">Nenhum escopo atribuído ainda.</small>
            )}
            {scopes.map((s) => (
              <div key={s} className="skill-pick on">
                <span className="skill-check"><i className="fa-solid fa-check"></i></span>
                <span className="mono">{s}</span>
                <PoButton
                  type="button"
                  className="btn-mini ghost xs u-t-failed u-ml-auto"
                  onClick={() => removeScope(s)}
                  title={sharedLock ? 'Agente compartilhado — somente Administrador Global' : 'Remover escopo'}
                  disabled={sharedLock}
                >
                  <i className="fa-solid fa-trash"></i>
                </PoButton>
              </div>
            ))}
          </div>

          <div className="form-label u-mt-12">Adicionar escopo</div>
          <div className="u-row u-items-center u-gap-6 u-mt-6">
            <PoInput
              className="ctl mono"
              style={{ maxWidth: 280 }}
              value={scopeDraft}
              placeholder="ex.: business_rules"
              onChange={(e) => setScopeDraft(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); addScope(scopeDraft) } }}
              disabled={sharedLock}
            />
            <PoButton type="button" className="btn-mini ghost" onClick={() => addScope(scopeDraft)} disabled={sharedLock}>
              <i className="fa-solid fa-plus"></i> Adicionar
            </PoButton>
          </div>
          <div className="u-row u-gap-6 u-mt-8">
            {KNOWN_SCOPES.filter((k) => !scopes.some((s) => s.toLowerCase() === k.toLowerCase())).map((k) => (
              <PoButton key={k} type="button" className="skill-pick" onClick={() => addScope(k)} disabled={sharedLock}>
                <span className="skill-check"><i className="fa-solid fa-plus"></i></span>
                <span className="mono">{k}</span>
              </PoButton>
            ))}
          </div>
          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> Salvo via <code>PUT /api/agents/{'{id}'}/knowledge-scopes</code> ao concluir.
          </div>
        </Panel>
      )}

      {/* Navegacao prev/next */}
      <div className="u-row u-justify-between u-items-center u-mt-12">
        <PoButton
          type="button"
          className="btn-mini ghost"
          onClick={() => setStepIdx((i) => Math.max(0, i - 1))}
          disabled={stepIdx === 0}
        >
          <i className="fa-solid fa-chevron-left"></i> Voltar
        </PoButton>
        <span className="muted u-fs-12">
          Passo {stepIdx + 1} de {STEPS.length} · {STEPS[stepIdx].label}
        </span>
        {stepIdx < STEPS.length - 1 ? (
          <PoButton
            type="button"
            className="btn-mini brand"
            onClick={handleNext}
            disabled={saving}
          >
            {saving
              ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Avançando…</>
              : <>Próximo <i className="fa-solid fa-chevron-right"></i></>}
          </PoButton>
        ) : (
          <PoButton
            type="button"
            className="btn-mini brand"
            onClick={handleSave}
            disabled={saving}
          >
            {saving
              ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
              : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        )}
      </div>
    </div>
  )
}
