import { PoBreadcrumb, PoButton, PoInput, PoSelect, PoButtonGroup, PoTextarea } from '../../components/po/Controls'
import { PoDialog } from '../../components/po/Dialog'
// PromptTemplatesPage — catalogo de prompt templates do orquestrador.
// Lista agrupada por categoria (groupBy) + tooltip no hover + detalhe + modal
// criar/editar. Segue o padrao de campos: name, displayName, groupBy, description,
// tooltip, version, content (+ createdBy/updatedBy = users._id no backend).
import { useMemo, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { renderMarkdownBody, splitFrontmatter } from '../../lib/markdown'
import {
  useCreatePromptTemplate,
  useDeletePromptTemplate,
  usePromptTemplates,
  useUpdatePromptTemplate,
} from '../../hooks/usePromptTemplates'
import {
  documentOfTemplate,
  useBootstrapTemplates,
  useMyBootstrapDocuments,
  useUpdateBootstrapTemplate,
} from '../../hooks/useBootstrapDocuments'
import { useAuth } from '../../lib/auth'
import type { BootstrapTemplateDto, PromptTemplateDto } from '../../types/api'

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000'
const NO_GROUP = 'Sem categoria'
// RIC-280: os modelos de bootstrap vivem em bootstrap_documents, nao em prompt_templates. Entram
// nesta lista como itens virtuais da categoria "bootstrap" para serem vistos e editados no mesmo
// lugar dos demais modelos; o id com prefixo e o que desvia o salvamento para o endpoint certo.
// Sao dois: o AGENTS.md, generico (harness e Portal, igual para todo projeto), e o PROJECT.md,
// com o catalogo de cada projeto, renderizado em .ai/<slug>/PROJECT.md.
const BOOTSTRAP_ID_PREFIX = 'bootstrap:'
const BOOTSTRAP_GROUP = 'bootstrap'

function isBootstrapId(id: string | null | undefined) {
  return !!id && id.startsWith(BOOTSTRAP_ID_PREFIX)
}

function bootstrapFileOf(id: string) {
  return id.slice(BOOTSTRAP_ID_PREFIX.length)
}

function isGenericBootstrap(dto: BootstrapTemplateDto) {
  return dto.forbiddenPlaceholders.length > 0
}

function bootstrapDescription(dto: BootstrapTemplateDto) {
  return isGenericBootstrap(dto)
    ? `Modelo do ${dto.fileName} da raiz, GENERICO: o mesmo para todo projeto, so harness e execucao pelo Portal. Nao aceita marcador de projeto (${dto.forbiddenPlaceholders.join(', ')}); o que e do projeto vai no PROJECT.md.`
    : `Modelo do .ai/<slug>/${dto.fileName}, renderizado POR PROJETO a partir dos subprojetos, workflows, agentes e servidores MCP cadastrados. Marcadores: ${dto.requiredPlaceholders.join(', ')}.`
}

function bootstrapAsTemplate(dto: BootstrapTemplateDto, version: string | undefined, canEdit: boolean): PromptTemplateDto {
  return {
    id: BOOTSTRAP_ID_PREFIX + dto.fileName,
    name: dto.fileName,
    displayName: `Bootstrap · ${dto.fileName} (modelo)`,
    content: dto.template,
    version: version ? `v${version}` : 'modelo',
    description: bootstrapDescription(dto),
    groupBy: BOOTSTRAP_GROUP,
    tooltip: `Editar AQUI, nunca no arquivo: a Sincronizacao do Ambiente regrava o ${dto.fileName} do projeto ativo.`,
    createdBy: EMPTY_GUID,
    updatedBy: null,
    isActive: true,
    createdAt: dto.updatedAt,
    updatedAt: dto.updatedAt,
    projectId: null,
    canEdit,
  }
}

/** Regras do modelo, as mesmas que a API cobra: marcador obrigatorio ausente e marcador proibido presente. */
function placeholderProblems(dto: BootstrapTemplateDto, content: string) {
  return {
    missing: dto.requiredPlaceholders.filter((p) => !content.includes(p)),
    forbidden: dto.forbiddenPlaceholders.filter((p) => content.includes(p)),
  }
}

// RIC-282: a API so devolve o catalogo compartilhado (_shared) ao Administrador Global
// (SharedPromptTemplatePolicy). Sem este aviso, quem nao e Admin Global ve so os modelos do
// projeto ativo e conclui que a lista perdeu itens.
const SHARED_HIDDEN_NOTE =
  'Os modelos do catálogo compartilhado (_shared) e os de bootstrap só aparecem para o Administrador Global. Aqui ficam apenas os modelos do projeto ativo.'

type ScopeFilter = 'all' | 'shared' | 'project'

const SCOPE_OPTIONS: ReadonlyArray<{ value: ScopeFilter; label: string }> = [
  { value: 'all', label: 'Todos' },
  { value: 'shared', label: '_shared' },
  { value: 'project', label: 'Projeto' },
]

function templateLabel(t: PromptTemplateDto) {
  return t.displayName || t.name
}

function templateGroup(t: PromptTemplateDto) {
  return t.groupBy?.trim() || NO_GROUP
}

function isShared(t: PromptTemplateDto) {
  return !t.projectId
}

function rowTitle(t: PromptTemplateDto) {
  const label = templateLabel(t)
  if (!label.includes('/')) return label
  return label.slice(label.lastIndexOf('/') + 1) || label
}

function rowSubtitle(t: PromptTemplateDto) {
  const label = templateLabel(t)
  if (!label.includes('/')) return t.description || t.name
  const folder = label
    .slice(0, label.lastIndexOf('/'))
    .split('/')
    .filter((part) => part !== 'templates')
    .join('/')
  return folder || t.name
}

// Papel da pasta de um modelo de arquivo, para distinguir arquivos de mesmo nome
// (ex.: spec-assistant/{prompt,result,continuation}/tecnico.md).
const FOLDER_ROLE_LABELS: Readonly<Record<string, string>> = {
  prompt: 'prompt',
  result: 'resultado',
  continuation: 'continuação',
  guardrails: 'guardrails',
  condition: 'condição',
}

/** Última pasta do caminho do modelo, traduzida quando é um papel conhecido. Null sem pasta. */
function folderRole(t: PromptTemplateDto) {
  const label = templateLabel(t)
  if (!label.includes('/')) return null
  const folder = label.slice(0, label.lastIndexOf('/')).split('/').filter((part) => part && part !== 'templates')
  const last = folder[folder.length - 1]
  if (!last) return null
  return FOLDER_ROLE_LABELS[last.toLowerCase()] ?? last
}

/** Título da linha: o nome do arquivo e, quando outro modelo da lista tem o mesmo nome, o papel
 *  da pasta (ex.: "tecnico.md — resultado"), para os itens não ficarem iguais na lista. */
function rowHeading(t: PromptTemplateDto, repeated: ReadonlySet<string>) {
  const title = rowTitle(t)
  if (!repeated.has(title.toLowerCase())) return title
  const role = folderRole(t)
  return role ? `${title} — ${role}` : title
}

function matchesSearch(t: PromptTemplateDto, term: string) {
  if (!term) return true
  return [t.name, t.displayName, t.description, t.groupBy]
    .some((field) => (field ?? '').toLowerCase().includes(term))
}
// Categorias sugeridas no autocomplete (o campo e texto livre).
const SUGGESTED_GROUPS = [
  'DevOps', 'Skills', 'Agents', 'Component', 'MongoDB',
  'SDD Workflow', 'Mesa Redonda', 'Integracao',
]

type FormState = {
  name: string
  displayName: string
  groupBy: string
  description: string
  tooltip: string
  version: string
  content: string
}

const emptyForm: FormState = {
  name: '', displayName: '', groupBy: '', description: '', tooltip: '', version: '', content: '',
}

function fmtDate(iso: string) {
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

function authorLabel(id: string | null | undefined) {
  if (!id || id === EMPTY_GUID) return 'Sistema'
  return 'Usuário'
}

export function PromptTemplatesPage() {
  const { data: promptTemplates, isFetching } = usePromptTemplates()
  const { isGlobalAdmin } = useAuth()
  const { data: bootstrapTemplates } = useBootstrapTemplates(isGlobalAdmin)
  const { data: myBootstrap } = useMyBootstrapDocuments(isGlobalAdmin)
  const createTemplate = useCreatePromptTemplate()
  const updateTemplate = useUpdatePromptTemplate()
  const updateBootstrap = useUpdateBootstrapTemplate()
  const deleteTemplate = useDeletePromptTemplate()
  const confirm = useConfirm()
  const toast = useToast()

  // Modelos de bootstrap (RIC-280) na frente da lista: sao os itens que o operador mais procura.
  const templates = useMemo<PromptTemplateDto[] | undefined>(() => {
    if (!promptTemplates && !bootstrapTemplates) return undefined
    const bootstrap = (bootstrapTemplates ?? []).map((dto) =>
      bootstrapAsTemplate(dto, documentOfTemplate(myBootstrap, dto.fileName)?.version, isGlobalAdmin),
    )
    return [...bootstrap, ...(promptTemplates ?? [])]
  }, [promptTemplates, bootstrapTemplates, myBootstrap, isGlobalAdmin])

  const bootstrapDtoOf = (id: string | null | undefined) =>
    id && isBootstrapId(id) ? bootstrapTemplates?.find((dto) => dto.fileName === bootstrapFileOf(id)) : undefined

  const [selId, setSelId] = useState<string | null>(null)
  const [editingId, setEditingId] = useState<string | null>(null) // null = criar
  const [showModal, setShowModal] = useState(false)
  const [form, setForm] = useState<FormState>(emptyForm)
  const [modalView, setModalView] = useState<'code' | 'preview'>('code')
  const [detailView, setDetailView] = useState<'code' | 'preview'>('code')
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('')
  const [scope, setScope] = useState<ScopeFilter>('all')
  const [collapsed, setCollapsed] = useState<ReadonlySet<string>>(() => new Set())

  const term = search.trim().toLowerCase()

  const searched = useMemo(
    () => (templates ?? []).filter(
      (t) => (scope === 'all' || (scope === 'shared') === isShared(t)) && matchesSearch(t, term),
    ),
    [templates, scope, term],
  )

  const categories = useMemo(() => {
    const counts = new Map<string, number>()
    for (const t of searched) counts.set(templateGroup(t), (counts.get(templateGroup(t)) ?? 0) + 1)
    if (category && !counts.has(category)) counts.set(category, 0)
    return Array.from(counts.entries())
      .sort(([a], [b]) => a.localeCompare(b, 'pt-BR'))
      .map(([name, count]) => ({ name, count }))
  }, [searched, category])

  const groups = useMemo(() => {
    const map = new Map<string, PromptTemplateDto[]>()
    for (const t of searched) {
      const key = templateGroup(t)
      if (category && key !== category) continue
      if (!map.has(key)) map.set(key, [])
      map.get(key)!.push(t)
    }
    return Array.from(map.entries())
      .sort(([a], [b]) => a.localeCompare(b, 'pt-BR'))
      .map(([name, items]) => ({
        name,
        items: items.sort((a, b) => templateLabel(a).localeCompare(templateLabel(b), 'pt-BR')),
      }))
  }, [searched, category])

  const visible = useMemo(() => groups.flatMap((g) => g.items), [groups])

  // Nomes de arquivo que aparecem mais de uma vez na lista: esses ganham o papel da pasta no título.
  const repeatedTitles = useMemo(() => {
    const counts = new Map<string, number>()
    for (const t of visible) {
      const key = rowTitle(t).toLowerCase()
      counts.set(key, (counts.get(key) ?? 0) + 1)
    }
    return new Set(Array.from(counts).filter(([, n]) => n > 1).map(([key]) => key))
  }, [visible])

  const activeId = useMemo(() => {
    if (selId && visible.some((t) => t.id === selId)) return selId
    return visible[0]?.id ?? selId
  }, [visible, selId])

  const selected = useMemo(
    () => templates?.find((t) => t.id === activeId) ?? null,
    [templates, activeId],
  )

  // RIC-191: canEdit=false = item bloqueado para o usuario da sessao (default true).
  const selCanEdit = !selected || selected.canEdit !== false

  const contentLines = useMemo(
    () => Math.max(1, (selected?.content ?? '').split(/\r?\n/).length),
    [selected],
  )

  const formLines = useMemo(
    () => Math.max(1, (form.content || '').split(/\r?\n/).length),
    [form.content],
  )

  const detailPreview = useMemo(
    () => renderMarkdownBody(splitFrontmatter(selected?.content ?? '').body),
    [selected],
  )
  const modalPreview = useMemo(
    () => renderMarkdownBody(splitFrontmatter(form.content).body),
    [form.content],
  )

  const filtersActive = !!term || !!category || scope !== 'all'
  const allCollapsed = groups.length > 0 && groups.every((g) => collapsed.has(g.name))

  const clearFilters = () => {
    setSearch('')
    setCategory('')
    setScope('all')
  }

  const toggleGroup = (name: string) =>
    setCollapsed((prev) => {
      const next = new Set(prev)
      if (next.has(name)) next.delete(name)
      else next.add(name)
      return next
    })

  const toggleAllGroups = () =>
    setCollapsed(allCollapsed ? new Set() : new Set(groups.map((g) => g.name)))

  const emptyMessage = filtersActive
    ? 'Nenhum modelo para os filtros aplicados.'
    : isFetching ? 'Carregando…' : 'Nenhum modelo cadastrado.'

  const groupSuggestions = useMemo(() => {
    const set = new Set<string>(SUGGESTED_GROUPS)
    for (const t of templates ?? []) if (t.groupBy?.trim()) set.add(t.groupBy.trim())
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'pt-BR'))
  }, [templates])

  const openCreate = () => {
    setEditingId(null)
    setForm(emptyForm)
    setModalView('code')
    setShowModal(true)
  }

  const openEdit = (t: PromptTemplateDto) => {
    setEditingId(t.id)
    setForm({
      name: t.name,
      displayName: t.displayName ?? '',
      groupBy: t.groupBy ?? '',
      description: t.description ?? '',
      tooltip: t.tooltip ?? '',
      version: t.version ?? '',
      content: t.content ?? '',
    })
    setModalView('code')
    setShowModal(true)
  }

  const saving = createTemplate.isPending || updateTemplate.isPending || updateBootstrap.isPending
  const canSave = form.name.trim() && form.content.trim() && !saving
  const editingBootstrap = isBootstrapId(editingId)

  const handleSave = async () => {
    if (!canSave) return
    if (editingBootstrap) {
      const dto = bootstrapDtoOf(editingId)
      if (!dto) return
      const { missing, forbidden } = placeholderProblems(dto, form.content)
      if (missing.length > 0) {
        toast.error('Marcadores obrigatórios ausentes', `O modelo precisa manter ${missing.join(', ')}.`)
        return
      }
      if (forbidden.length > 0) {
        toast.error(
          'Marcadores de projeto no modelo genérico',
          `O ${dto.fileName} é o mesmo para todo projeto: tire ${forbidden.join(', ')}. O que é do projeto vai no PROJECT.md.`,
        )
        return
      }
      try {
        await updateBootstrap.mutateAsync({ file: dto.fileName, template: form.content })
        setShowModal(false)
        setForm(emptyForm)
        setEditingId(null)
        toast.success(`Modelo do ${dto.fileName} atualizado`, 'Os projetos foram re-renderizados; o sino avisa quem precisa sincronizar.')
      } catch {
        toast.error('Falha ao salvar', 'Verifique os marcadores e tente novamente.')
      }
      return
    }
    const payload = {
      name: form.name.trim(),
      content: form.content,
      displayName: form.displayName.trim() || undefined,
      groupBy: form.groupBy.trim() || undefined,
      description: form.description.trim() || undefined,
      tooltip: form.tooltip.trim() || undefined,
      version: form.version.trim() || undefined,
    }
    const isEdit = !!editingId
    try {
      const saved = editingId
        ? await updateTemplate.mutateAsync({ id: editingId, payload })
        : await createTemplate.mutateAsync(payload)
      setShowModal(false)
      setForm(emptyForm)
      setEditingId(null)
      if (!isEdit) setSearch('')
      if (category && category !== templateGroup(saved)) setCategory('')
      if (scope !== 'all' && (scope === 'shared') !== isShared(saved)) setScope('all')
      setSelId(saved.id)
      toast.success(isEdit ? 'Modelo atualizado' : 'Modelo criado', `"${payload.name}" foi salvo.`)
    } catch {
      toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
    }
  }

  const handleDelete = async (t: PromptTemplateDto) => {
    const label = t.displayName || t.name
    const ok = await confirm({
      title: 'Remover modelo?',
      message: <>O modelo <b>{label}</b> será removido do catálogo. Deseja continuar?</>,
      confirmLabel: 'Remover',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await deleteTemplate.mutateAsync(t.id)
      if (selId === t.id) setSelId(null)
      toast.success('Modelo removido', `"${label}" saiu do catálogo.`)
    } catch {
      toast.error('Falha ao remover', 'Tente novamente em instantes.')
    }
  }

  return (
    <div className="pt-page">
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Orquestração</li>
          <li>Modelos de Prompt</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Modelos de Prompt</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching && <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>}
              {!isFetching && templates && (
                <>
                  {filtersActive ? `${visible.length} de ${templates.length}` : templates.length} modelos · {groups.length} categorias
                </>
              )}
            </div>
            <PoButton className="btn-mini brand" onClick={openCreate}>
              <i className="fa-solid fa-plus"></i> Novo modelo
            </PoButton>
          </div>
        </div>
      </div>

      <div className="pt-layout">
        <Panel title="Modelos" sub={`· ${visible.length}`} className="pt-list-panel">
          <div className="pt-filters">
            <div className="pt-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                className="form-input sm"
                type="search"
                value={search}
                placeholder="Buscar por nome ou descrição…"
                aria-label="Buscar modelo"
                onChange={(e) => setSearch(e.target.value)}
              />
            </div>
            <div className="u-row u-items-center u-gap-6">
              <PoSelect
                className="form-input sm u-flex-1"
                value={category}
                aria-label="Filtrar por categoria"
                onChange={(e) => setCategory(e.target.value)}
              >
                <option value="">Todas as categorias ({searched.length})</option>
                {categories.map((c) => (
                  <option key={c.name} value={c.name}>{c.name} ({c.count})</option>
                ))}
              </PoSelect>
              <PoButton
                type="button"
                className="btn-mini ghost"
                onClick={toggleAllGroups}
                disabled={!groups.length}
                title={allCollapsed ? 'Expandir todas as categorias' : 'Recolher todas as categorias'}
                aria-label={allCollapsed ? 'Expandir todas as categorias' : 'Recolher todas as categorias'}
              >
                <i className={`fa-solid ${allCollapsed ? 'fa-angles-down' : 'fa-angles-up'}`}></i>
              </PoButton>
            </div>
            {isGlobalAdmin && (
              <PoButtonGroup className="pt-scope-filter" role="group" aria-label="Filtrar por escopo">
                {SCOPE_OPTIONS.map((o) => (
                  <PoButton
                    key={o.value}
                    type="button"
                    className={`chip${scope === o.value ? ' chip-on' : ''}`}
                    aria-pressed={scope === o.value}
                    onClick={() => setScope(o.value)}
                  >
                    {o.label}
                  </PoButton>
                ))}
              </PoButtonGroup>
            )}
            {!isGlobalAdmin && (
              <div className="muted u-fs-11" role="note" data-testid="pt-shared-hidden-note">
                <i className="fa-solid fa-circle-info u-mr-8"></i>
                {SHARED_HIDDEN_NOTE}
              </div>
            )}
          </div>
          <div className="pt-list">
            {!visible.length && (
              <div className="u-empty-cell">
                <div>{emptyMessage}</div>
                {filtersActive && (
                  <PoButton type="button" className="btn-mini ghost u-mt-8" onClick={clearFilters}>
                    <i className="fa-solid fa-filter-circle-xmark"></i> Limpar filtros
                  </PoButton>
                )}
              </div>
            )}
            {groups.map((g) => {
              const open = !!term || !collapsed.has(g.name)
              return (
                <div key={g.name} className="pt-group">
                  <PoButton
                    type="button"
                    className="pt-group-head"
                    aria-expanded={open}
                    onClick={() => toggleGroup(g.name)}
                  >
                    <i className={`fa-solid ${open ? 'fa-chevron-down' : 'fa-chevron-right'}`}></i>
                    <span>{g.name}</span>
                    <span className="pt-group-count">{g.items.length}</span>
                  </PoButton>
                  {open && g.items.map((t) => (
                    <div
                      key={t.id}
                      className={`pt-row${activeId === t.id ? ' active' : ''}`}
                      onClick={() => setSelId(t.id)}
                      title={t.tooltip ? `${t.tooltip}
${t.name}` : t.name}
                    >
                      <span className="pt-ic" title={isShared(t) ? 'Compartilhado (_shared)' : 'Do projeto'}>
                        <i className={`fa-solid ${isShared(t) ? 'fa-globe' : 'fa-file-lines'}`}></i>
                      </span>
                      <div className="pt-meta">
                        <b>{rowHeading(t, repeatedTitles)}</b>
                        <small className="pt-scope">{rowSubtitle(t)}</small>
                      </div>
                      <span className="ver-chip">{t.version}</span>
                    </div>
                  ))}
                </div>
              )
            })}
          </div>
        </Panel>

        {selected && (
          <Panel
            className="pt-detail-panel"
            title={selected.displayName || selected.name}
            sub={selected.groupBy ? `· ${selected.groupBy}` : undefined}
            actions={
              <div className="pt-tools">
                {!selCanEdit && (
                  <span className="chip soft" title="Apenas o Administrador Global pode editar">Somente leitura</span>
                )}
                <PoButton
                  className="btn-mini ghost"
                  onClick={() => openEdit(selected)}
                  disabled={!selCanEdit}
                  title={selCanEdit ? undefined : 'Apenas o Administrador Global pode editar'}
                >
                  <i className="fa-solid fa-pen"></i> Editar
                </PoButton>
                {!isBootstrapId(selected.id) && (
                  <PoButton
                    className="btn-mini ghost"
                    onClick={() => void handleDelete(selected)}
                    disabled={deleteTemplate.isPending || !selCanEdit}
                    title={selCanEdit ? 'Remover do catálogo' : 'Apenas o Administrador Global pode editar'}
                  >
                    <i className="fa-solid fa-trash"></i>
                  </PoButton>
                )}
              </div>
            }
          >
            <div className="pt-info">
              <span><i className="fa-solid fa-layer-group"></i> {selected.groupBy || NO_GROUP}</span>
              <span>
                <i className={`fa-solid ${isShared(selected) ? 'fa-globe' : 'fa-folder'}`}></i>
                {isShared(selected) ? 'Compartilhado (_shared)' : 'Do projeto'}
              </span>
              <span><i className="fa-regular fa-clock"></i> atualizado em {fmtDate(selected.updatedAt)}</span>
              <span><i className="fa-regular fa-user"></i> {authorLabel(selected.createdBy)}</span>
              <span><i className="fa-solid fa-code-branch"></i> {selected.version}</span>
            </div>
            {selected.description && <p className="pt-desc">{selected.description}</p>}

            {/* Editor de prompt (mesmo componente da tela de Habilidades: toolbar +
                gutter de linhas + area de codigo). Preenche a altura do painel. */}
            <div className="smd pt-editor">
              <div className="smd-toolbar">
                <span className="smd-file">
                  <i className="fa-solid fa-file-code"></i> {selected.name} · {selected.version}
                </span>
                <span className="smd-spacer" />
                <div className="smd-toggle">
                  <PoButton
                    type="button"
                    className={`smd-tg${detailView === 'code' ? ' active' : ''}`}
                    onClick={() => setDetailView('code')}
                  >
                    <i className="fa-solid fa-code"></i> Código
                  </PoButton>
                  <PoButton
                    type="button"
                    className={`smd-tg${detailView === 'preview' ? ' active' : ''}`}
                    onClick={() => setDetailView('preview')}
                  >
                    <i className="fa-solid fa-eye"></i> Preview
                  </PoButton>
                </div>
              </div>
              {detailView === 'code' ? (
                <div className="smd-codewrap pt-codewrap">
                  <div className="smd-gutter">
                    {Array.from({ length: contentLines }, (_, i) => <span key={i}>{i + 1}</span>)}
                  </div>
                  <pre className="smd-code pt-code">{selected.content}</pre>
                </div>
              ) : (
                <div
                  className="smd-preview pt-preview"
                  dangerouslySetInnerHTML={{ __html: detailPreview || '<p class="smd-empty">Sem conteúdo para pré-visualizar.</p>' }}
                />
              )}
            </div>

            <div className="panel-mini-foot">
              {isBootstrapId(selected.id) ? (
                <>
                  <i className="fa-solid fa-puzzle-piece"></i> Marcadores obrigatórios:{' '}
                  <code className="mono">{(bootstrapDtoOf(selected.id)?.requiredPlaceholders ?? []).join(' ')}</code>.{' '}
                  {bootstrapDtoOf(selected.id) && isGenericBootstrap(bootstrapDtoOf(selected.id)!) ? (
                    <>
                      Genérico: o mesmo texto vai para todo projeto, e marcador de projeto é recusado (
                      <code className="mono">{bootstrapDtoOf(selected.id)!.forbiddenPlaceholders.join(' ')}</code>).
                    </>
                  ) : (
                    <>Cada projeto recebe este modelo renderizado com o próprio catálogo em .ai/&lt;slug&gt;/PROJECT.md.</>
                  )}{' '}
                  A versão incrementa quando o texto final muda e o sino avisa quem precisa rodar a Sincronização do
                  Ambiente.
                </>
              ) : (
                <>
                  <i className="fa-solid fa-puzzle-piece"></i> Variáveis <code className="mono">{'{{…}}'}</code> são
                  resolvidas em tempo de execução pelo orquestrador.
                </>
              )}
            </div>
          </Panel>
        )}
      </div>

      {showModal && (
        <div className="modal-scrim">
          <PoDialog className="modal w-640">
            <div className="modal-head">
              <div>
                <i className={`fa-solid ${editingId ? 'fa-pen' : 'fa-plus'} u-mr-8`}></i>
                <b>{editingId ? 'Editar modelo' : 'Novo modelo'}</b>
              </div>
              <PoButton className="modal-x" onClick={() => setShowModal(false)}>
                <i className="fa-solid fa-xmark"></i>
              </PoButton>
            </div>
            <div className="modal-body u-col u-gap-12">
              <div className="u-row u-gap-12">
                <div className="u-flex-1">
                  <label className="form-label">Nome (chave) *</label>
                  <PoInput
                    className="form-input"
                    value={form.name}
                    placeholder="Ex.: Spec Writer"
                    disabled={editingBootstrap}
                    onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
                  />
                </div>
                <div className="u-minw-140">
                  <label className="form-label">Versão</label>
                  <PoInput
                    className="form-input"
                    value={form.version}
                    placeholder="v1"
                    onChange={(e) => setForm((f) => ({ ...f, version: e.target.value }))}
                  />
                </div>
              </div>
              <div className="u-row u-gap-12">
                <div className="u-flex-1">
                  <label className="form-label">Nome de exibição</label>
                  <PoInput
                    className="form-input"
                    value={form.displayName}
                    placeholder="Cai no nome se vazio"
                    onChange={(e) => setForm((f) => ({ ...f, displayName: e.target.value }))}
                  />
                </div>
                <div className="u-flex-1">
                  <label className="form-label">Categoria (groupBy)</label>
                  <PoInput
                    className="form-input"
                    list="pt-groupby-list"
                    value={form.groupBy}
                    placeholder="Ex.: DevOps, Agents, MongoDB"
                    disabled={editingBootstrap}
                    onChange={(e) => setForm((f) => ({ ...f, groupBy: e.target.value }))}
                  />
                  <datalist id="pt-groupby-list">
                    {groupSuggestions.map((g) => <option key={g} value={g} />)}
                  </datalist>
                </div>
              </div>
              <div>
                <label className="form-label">Descrição</label>
                <PoInput
                  className="form-input"
                  value={form.description}
                  placeholder="Para que serve este modelo"
                  onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
                />
              </div>
              <div>
                <label className="form-label">Tooltip <span className="muted">(aparece ao passar o mouse na lista)</span></label>
                <PoInput
                  className="form-input"
                  value={form.tooltip}
                  placeholder="Explicação curta exibida no hover"
                  onChange={(e) => setForm((f) => ({ ...f, tooltip: e.target.value }))}
                />
              </div>
              <div>
                <label className="form-label">Conteúdo *</label>
                {/* Mesmo editor da tela de Habilidades: toolbar + gutter de linhas
                    + area de codigo editavel. */}
                <div className="smd">
                  <div className="smd-toolbar">
                    <span className="smd-file"><i className="fa-solid fa-file-code"></i> prompt</span>
                    <span className="smd-spacer" />
                    <span className="muted u-fs-11 u-mr-8">{formLines} linha{formLines !== 1 ? 's' : ''}</span>
                    <div className="smd-toggle">
                      <PoButton
                        type="button"
                        className={`smd-tg${modalView === 'code' ? ' active' : ''}`}
                        onClick={() => setModalView('code')}
                      >
                        <i className="fa-solid fa-code"></i> Editar
                      </PoButton>
                      <PoButton
                        type="button"
                        className={`smd-tg${modalView === 'preview' ? ' active' : ''}`}
                        onClick={() => setModalView('preview')}
                      >
                        <i className="fa-solid fa-eye"></i> Preview
                      </PoButton>
                    </div>
                  </div>
                  {modalView === 'code' ? (
                    <div className="smd-codewrap">
                      <div className="smd-gutter">
                        {Array.from({ length: formLines }, (_, i) => <span key={i}>{i + 1}</span>)}
                      </div>
                      <PoTextarea
                        className="smd-code"
                        value={form.content}
                        spellCheck={false}
                        placeholder={'# Sistema\nVocê é o …\n\nVariáveis {{…}} são resolvidas em tempo de execução.'}
                        onChange={(e) => setForm((f) => ({ ...f, content: e.target.value }))}
                      />
                    </div>
                  ) : (
                    <div
                      className="smd-preview"
                      dangerouslySetInnerHTML={{ __html: modalPreview || '<p class="smd-empty">Sem conteúdo para pré-visualizar.</p>' }}
                    />
                  )}
                </div>
              </div>
            </div>
            <div className="modal-foot">
              <PoButton className="btn-mini ghost" onClick={() => setShowModal(false)} disabled={saving}>
                Cancelar
              </PoButton>
              <PoButton className="btn-mini brand" onClick={handleSave} disabled={!canSave}>
                {saving
                  ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                  : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
            </div>
          </PoDialog>
        </div>
      )}
    </div>
  )
}
