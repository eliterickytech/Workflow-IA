import { PoButton, PoTextarea, PoBreadcrumb, PoInput } from '../../components/po/Controls'
import { PoActions } from '../../components/po/Actions'
// Pagina dedicada de Instrucoes e Diagramas de um subprojeto (RIC-90 + RIC-92).
// Full-width, no padrao da tela de Modelos de Prompt. O painel esquerdo tem
// DUAS secoes: "Modelos" (templates de prompt_templates agrupados por groupBy -
// clicar carrega SO o conteudo no editor) e "Cadastrados" (as instrucoes/
// diagramas ja salvos neste subprojeto). Fonte da verdade e o backend; cada
// mutacao devolve o SubProjectDto atualizado, usado para re-hidratar o estado.
import { useEffect, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { renderMarkdownBody, splitFrontmatter } from '../../lib/markdown'
import { usePromptTemplates } from '../../hooks/usePromptTemplates'
import {
  useAddSubProjectDiagram,
  useAddSubProjectInstruction,
  useRemoveSubProjectDiagram,
  useRemoveSubProjectInstruction,
  useReorderSubProjectInstructions,
  useSubProject,
  useUpdateSubProjectDiagram,
  useUpdateSubProjectInstruction,
} from '../../hooks/useSubProjects'
import type {
  PromptTemplateDto,
  SubProjectDiagramDto,
  SubProjectDto,
  SubProjectInstructionDto,
} from '../../types/api'

type Tab = 'instructions' | 'diagrams'

const NO_GROUP = 'Sem categoria'
const SUGGESTED_CATEGORIES = ['Arquitetura', 'Camadas', 'Padroes', 'Endpoints', 'Build', 'Testes', 'Geral']

// Grupos (groupBy) de prompt_templates consumidos como modelos neste modulo. So
// templates desses grupos aparecem na secao "Modelos" (match case-insensitive).
// Objeto `as const` no lugar de `enum` (o projeto usa erasableSyntaxOnly).
const PromptTemplateGroup = {
  Project: 'Projeto',
} as const

// Dica exibida como placeholder no editor de instrucao (o conteudo real agora
// vem de um template do prompt_templates ou e digitado do zero).
const INSTRUCTION_PLACEHOLDER = `# Contexto

Escolha um modelo na secao "Modelos" (esquerda) para carregar um conteudo base,
ou escreva a instrucao aqui.
`

const DIAGRAM_PLACEHOLDER = `graph TD
  A[Inicio] --> B[Fim]
`

function lineCount(s: string): number {
  return Math.max(1, (s || '').split(/\r?\n/).length)
}

// Preview de diagrama Mermaid. A dependencia e carregada sob demanda (lazy) e
// tratada como opcional: o especificador nao-literal evita resolucao estatica
// pelo TS/Vite, e falhas degradam com mensagem amigavel.
function MermaidPreview({ code }: { code: string }) {
  const [svg, setSvg] = useState('')
  const [err, setErr] = useState('')

  useEffect(() => {
    let cancelled = false
    setErr('')
    setSvg('')
    const spec = 'mer' + 'maid'
    import(/* @vite-ignore */ spec)
      .then(async (m: unknown) => {
        const mermaid = ((m as { default?: unknown }).default ?? m) as {
          initialize: (config: unknown) => void
          render: (id: string, code: string) => Promise<{ svg: string }>
        }
        mermaid.initialize({ startOnLoad: false, theme: 'dark', securityLevel: 'strict' })
        const res = await mermaid.render('mmd-' + Math.random().toString(36).slice(2), code)
        if (!cancelled) setSvg(res.svg)
      })
      .catch((e: unknown) => {
        if (!cancelled) setErr(e instanceof Error ? e.message : String(e))
      })
    return () => {
      cancelled = true
    }
  }, [code])

  if (err) {
    return (
      <div className="smd-preview">
        <p className="smd-empty">
          Nao foi possivel renderizar o Mermaid. Verifique a sintaxe ou instale a dependencia
          {' '}<code className="mono">mermaid</code> no frontend. ({err})
        </p>
      </div>
    )
  }
  if (!svg) {
    return <div className="smd-preview"><p className="smd-empty">Renderizando diagrama…</p></div>
  }
  return <div className="smd-preview mmd-preview" dangerouslySetInnerHTML={{ __html: svg }} />
}

// Editor de codigo compartilhado (mesmo visual do `smd` de Modelos de Prompt).
function CodeEditor({
  value,
  onChange,
  view,
  onView,
  fileLabel,
  preview,
  placeholder,
  disabled,
}: {
  value: string
  onChange: (v: string) => void
  view: 'code' | 'preview'
  onView: (v: 'code' | 'preview') => void
  fileLabel: string
  preview: React.ReactNode
  placeholder?: string
  disabled?: boolean
}) {
  const lines = useMemo(() => lineCount(value), [value])
  return (
    <div className="smd">
      <div className="smd-toolbar">
        <span className="smd-file"><i className="fa-solid fa-file-code"></i> {fileLabel}</span>
        <span className="smd-spacer" />
        <span className="muted u-fs-11 u-mr-8">{lines} linha{lines !== 1 ? 's' : ''}</span>
        <div className="smd-toggle">
          <PoButton type="button" className={`smd-tg${view === 'code' ? ' active' : ''}`} onClick={() => onView('code')}>
            <i className="fa-solid fa-code"></i> Editar
          </PoButton>
          <PoButton type="button" className={`smd-tg${view === 'preview' ? ' active' : ''}`} onClick={() => onView('preview')}>
            <i className="fa-solid fa-eye"></i> Preview
          </PoButton>
        </div>
      </div>
      {view === 'code' ? (
        <div className="smd-codewrap">
          <div className="smd-gutter">
            {Array.from({ length: lines }, (_, i) => <span key={i}>{i + 1}</span>)}
          </div>
          <PoTextarea
            className="smd-code"
            value={value}
            spellCheck={false}
            placeholder={placeholder}
            onChange={(e) => onChange(e.target.value)}
            disabled={disabled}
          />
        </div>
      ) : (
        preview
      )}
    </div>
  )
}

// Cabecalho de secao dentro do painel esquerdo.
function SectionTitle({ icon, children, action }: { icon: string; children: React.ReactNode; action?: React.ReactNode }) {
  return (
    <div
      className="u-row u-items-center u-gap-6"
      style={{ padding: '10px 8px 4px', fontSize: 11, fontWeight: 700, letterSpacing: '.04em', textTransform: 'uppercase', opacity: 0.75 }}
    >
      <i className={`fa-solid ${icon}`}></i>
      <span>{children}</span>
      {action && <span className="u-ml-auto">{action}</span>}
    </div>
  )
}

// Secao "Modelos": templates do prompt_templates do grupo PROJECT_TEMPLATE_GROUP.
// Clicar num template dispara onPick (carrega SO o conteudo no editor). Lista com
// scroll proprio (bounded) para nao encavalar a secao de cadastrados.
function TemplatePicker({ templates, onPick }: { templates: PromptTemplateDto[]; onPick: (t: PromptTemplateDto) => void }) {
  const items = useMemo(
    () => templates
      .filter((t) => (t.groupBy ?? '').trim().toLowerCase() === PromptTemplateGroup.Project.toLowerCase())
      .sort((a, b) => (a.displayName || a.name).localeCompare(b.displayName || b.name, 'pt-BR')),
    [templates],
  )

  return (
    <div className="pt-list" style={{ flex: '0 1 auto', minHeight: 0, maxHeight: '46%', overflowY: 'auto' }}>
      {items.length === 0 && (
        <div className="u-empty-cell">Nenhum modelo no grupo "Projeto". Cadastre em Modelos de Prompt com groupBy = Projeto.</div>
      )}
      {items.map((t) => (
        <div key={t.id} className="pt-row" onClick={() => onPick(t)} title={t.tooltip || t.description || undefined}>
          <span className="pt-ic"><i className="fa-solid fa-file-import"></i></span>
          <div className="pt-meta"><b>{t.displayName || t.name}</b><small className="pt-scope">{t.description || t.name}</small></div>
          <span className="ver-chip">{t.version}</span>
        </div>
      ))}
    </div>
  )
}

interface InstructionForm { category: string; title: string; content: string; order: number }
interface DiagramForm { name: string; content: string; format: string }

export function SubProjectContentPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data, isLoading } = useSubProject(id)
  const { data: templates } = usePromptTemplates()
  const [sp, setSp] = useState<SubProjectDto | null>(null)
  const [tab, setTab] = useState<Tab>('instructions')
  const confirm = useConfirm()
  const toast = useToast()

  useEffect(() => {
    if (data) setSp(data)
  }, [data])

  const instructions = useMemo<SubProjectInstructionDto[]>(
    () => [...(sp?.instructions ?? [])].sort((a, b) => a.order - b.order),
    [sp?.instructions],
  )
  const diagrams = useMemo<SubProjectDiagramDto[]>(() => sp?.diagrams ?? [], [sp?.diagrams])

  const goBack = () => navigate('/sub_projects')

  return (
    <div className="pt-page">
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Projetos</li>
          <li className="u-pointer" onClick={goBack}>Subprojetos</li>
          <li>Instrucoes & Diagramas</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            <i className="fa-solid fa-book"></i> Instrucoes & Diagramas
            {sp && <> · {sp.displayName || sp.name}</>}
            {sp?.canEdit === false && (
              <span className="chip soft" title="Apenas o Administrador Global pode editar">Somente leitura</span>
            )}
          </h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <PoButton className="btn-mini ghost" onClick={goBack}>
              <i className="fa-solid fa-arrow-left"></i> Voltar
            </PoButton>
          </div>
        </div>
      </div>

      {isLoading || !sp ? (
        <div className="u-empty-cell">Carregando…</div>
      ) : (
        <>
          <div className="tabbar u-row u-gap-6" style={{ marginBottom: 12 }}>
            <PoButton className={`btn-mini ${tab === 'instructions' ? 'brand' : 'ghost'}`} onClick={() => setTab('instructions')}>
              <i className="fa-solid fa-list-check"></i> Instrucoes <span className="pt-group-count">{instructions.length}</span>
            </PoButton>
            <PoButton className={`btn-mini ${tab === 'diagrams' ? 'brand' : 'ghost'}`} onClick={() => setTab('diagrams')}>
              <i className="fa-solid fa-diagram-project"></i> Diagramas <span className="pt-group-count">{diagrams.length}</span>
            </PoButton>
          </div>

          {tab === 'instructions'
            ? <InstructionsTab sp={sp} setSp={(s) => setSp(s)} instructions={instructions} templates={templates ?? []} confirm={confirm} toast={toast} />
            : <DiagramsTab sp={sp} setSp={(s) => setSp(s)} diagrams={diagrams} templates={templates ?? []} confirm={confirm} toast={toast} />}
        </>
      )}
    </div>
  )
}

type ConfirmFn = ReturnType<typeof useConfirm>
type ToastApi = ReturnType<typeof useToast>

function InstructionsTab({
  sp, setSp, instructions, templates, confirm, toast,
}: {
  sp: SubProjectDto
  setSp: (s: SubProjectDto) => void
  instructions: SubProjectInstructionDto[]
  templates: PromptTemplateDto[]
  confirm: ConfirmFn
  toast: ToastApi
}) {
  const add = useAddSubProjectInstruction()
  const update = useUpdateSubProjectInstruction()
  const remove = useRemoveSubProjectInstruction()
  const reorder = useReorderSubProjectInstructions()

  // RIC-191: canEdit=false = subprojeto bloqueado para o usuario da sessao (default true).
  const canEdit = sp.canEdit !== false

  const [selId, setSelId] = useState<string | 'new' | null>(null)
  const [view, setView] = useState<'code' | 'preview'>('code')
  const [form, setForm] = useState<InstructionForm>({ category: '', title: '', content: '', order: 0 })

  const savedGroups = useMemo(() => {
    const map = new Map<string, SubProjectInstructionDto[]>()
    for (const it of instructions) {
      const key = it.category?.trim() || NO_GROUP
      if (!map.has(key)) map.set(key, [])
      map.get(key)!.push(it)
    }
    return Array.from(map.entries()).sort(([a], [b]) => a.localeCompare(b, 'pt-BR'))
  }, [instructions])

  const categorySuggestions = useMemo(() => {
    const set = new Set<string>(SUGGESTED_CATEGORIES)
    for (const it of instructions) if (it.category?.trim()) set.add(it.category.trim())
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'pt-BR'))
  }, [instructions])

  const nextOrder = () => (instructions.length ? Math.max(...instructions.map((i) => i.order)) + 1 : 0)

  // Carrega SO o conteudo do template (RIC-92): categoria/titulo ficam para o usuario.
  const startFromTemplate = (t: PromptTemplateDto) => {
    setForm({ category: '', title: '', content: t.content, order: nextOrder() })
    setView('code')
    setSelId('new')
  }

  const selectItem = (it: SubProjectInstructionDto) => {
    setForm({ category: it.category, title: it.title, content: it.content, order: it.order })
    setView('code')
    setSelId(it.id)
  }

  const saving = add.isPending || update.isPending
  const canSave = form.category.trim().length > 0 && form.title.trim().length > 0 && form.content.trim().length > 0 && !saving

  const save = async () => {
    if (!canSave) return
    const payload = { category: form.category.trim(), title: form.title.trim(), content: form.content, order: form.order }
    try {
      const updated = selId === 'new'
        ? await add.mutateAsync({ id: sp.id, payload })
        : await update.mutateAsync({ id: sp.id, instructionId: selId as string, payload })
      setSp(updated)
      const match = (updated.instructions ?? []).find((i) => i.title === payload.title && i.category === payload.category)
      setSelId(match?.id ?? null)
      toast.success('Instrucao salva', `"${payload.title}" foi ${selId === 'new' ? 'criada' : 'atualizada'}.`)
    } catch {/* interceptor global */}
  }

  const del = async (it: SubProjectInstructionDto) => {
    const ok = await confirm({
      title: 'Remover instrucao?',
      message: <>A instrucao <b>{it.title}</b> sera removida. Deseja continuar?</>,
      confirmLabel: 'Remover', cancelLabel: 'Cancelar', tone: 'danger',
    })
    if (!ok) return
    try {
      const updated = await remove.mutateAsync({ id: sp.id, instructionId: it.id })
      setSp(updated)
      if (selId === it.id) setSelId(null)
      toast.success('Instrucao removida', `"${it.title}" saiu do subprojeto.`)
    } catch {
      toast.error('Falha ao remover', 'Tente novamente em instantes.')
    }
  }

  const move = async (it: SubProjectInstructionDto, dir: -1 | 1) => {
    const idx = instructions.findIndex((i) => i.id === it.id)
    const target = idx + dir
    if (target < 0 || target >= instructions.length) return
    const ordered = instructions.map((i) => i.id)
    ;[ordered[idx], ordered[target]] = [ordered[target], ordered[idx]]
    try {
      const updated = await reorder.mutateAsync({ id: sp.id, orderedIds: ordered })
      setSp(updated)
    } catch {/* interceptor */}
  }

  const previewNode = (
    <div
      className="smd-preview"
      dangerouslySetInnerHTML={{
        __html: renderMarkdownBody(splitFrontmatter(form.content).body) || '<p class="smd-empty">Sem conteudo para pre-visualizar.</p>',
      }}
    />
  )

  return (
    <div className="pt-layout">
      <div className="pt-list-panel panel">
        <SectionTitle icon="fa-shapes">Modelos (prompt_templates)</SectionTitle>
        <TemplatePicker templates={templates} onPick={(t) => { if (canEdit) startFromTemplate(t) }} />

        {instructions.length > 0 && (
          <>
            <div className="dd-sep" style={{ margin: '10px 8px 2px' }} />
            <SectionTitle icon="fa-list">Cadastradas ({instructions.length})</SectionTitle>
            <div className="pt-list" style={{ flex: '1 1 auto', minHeight: 0, overflowY: 'auto' }}>
              {savedGroups.map(([name, items]) => (
                <div key={name} className="pt-group">
                  <div className="pt-group-head"><i className="fa-solid fa-layer-group"></i> <span>{name}</span> <span className="pt-group-count">{items.length}</span></div>
                  {items.map((it) => (
                    <div key={it.id} className={`pt-row${selId === it.id ? ' active' : ''}`} onClick={() => selectItem(it)}>
                      <span className="pt-ic"><i className="fa-solid fa-file-lines"></i></span>
                      <div className="pt-meta"><b>{it.title}</b><small className="pt-scope">ordem {it.order}</small></div>
                      <PoActions className="row-actions">
                        <PoButton className="btn-mini ghost xs" title="Subir" onClick={(e) => { e.stopPropagation(); void move(it, -1) }} disabled={!canEdit}><i className="fa-solid fa-arrow-up"></i></PoButton>
                        <PoButton className="btn-mini ghost xs" title="Descer" onClick={(e) => { e.stopPropagation(); void move(it, 1) }} disabled={!canEdit}><i className="fa-solid fa-arrow-down"></i></PoButton>
                        <PoButton className="btn-mini ghost xs u-t-failed" title={canEdit ? 'Remover' : 'Apenas o Administrador Global pode editar'} onClick={(e) => { e.stopPropagation(); void del(it) }} disabled={!canEdit}><i className="fa-solid fa-trash"></i></PoButton>
                      </PoActions>
                    </div>
                  ))}
                </div>
              ))}
            </div>
          </>
        )}
      </div>

      <div className="pt-detail-panel panel">
        {selId === null ? (
          <div className="u-empty-cell">Escolha um modelo, clique numa instrucao cadastrada ou em "Em branco".</div>
        ) : (
          <div className="u-col u-gap-12" style={{ padding: '12px' }}>
            <div className="u-row u-gap-12">
              <div className="u-flex-1 u-col u-gap-4">
                <label className="form-label">Grupo (categoria) *</label>
                <PoInput className="form-input" list="spi-cat-list" value={form.category} placeholder="Ex.: Arquitetura, Endpoints" onChange={(e) => setForm((f) => ({ ...f, category: e.target.value }))} disabled={!canEdit} />
                <datalist id="spi-cat-list">{categorySuggestions.map((c) => <option key={c} value={c} />)}</datalist>
              </div>
              <div className="u-flex-1 u-col u-gap-4">
                <label className="form-label">Titulo *</label>
                <PoInput className="form-input" value={form.title} placeholder="Ex.: Padroes de CQRS" onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))} disabled={!canEdit} />
              </div>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Conteudo (markdown) *</label>
              <CodeEditor value={form.content} onChange={(v) => setForm((f) => ({ ...f, content: v }))} view={view} onView={setView} fileLabel={`${form.title || 'instrucao'}.md`} preview={previewNode} placeholder={INSTRUCTION_PLACEHOLDER} disabled={!canEdit} />
            </div>
            <div className="u-row u-justify-end u-gap-6">
              {selId !== 'new' && <PoButton className="btn-mini ghost u-t-failed" onClick={() => { const it = instructions.find((i) => i.id === selId); if (it) void del(it) }} disabled={!canEdit} title={canEdit ? undefined : 'Apenas o Administrador Global pode editar'}><i className="fa-solid fa-trash"></i> Remover</PoButton>}
              <PoButton className="btn-mini brand" onClick={() => void save()} disabled={!canSave || !canEdit} title={canEdit ? undefined : 'Apenas o Administrador Global pode editar'}>
                {saving ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}

function DiagramsTab({
  sp, setSp, diagrams, templates, confirm, toast,
}: {
  sp: SubProjectDto
  setSp: (s: SubProjectDto) => void
  diagrams: SubProjectDiagramDto[]
  templates: PromptTemplateDto[]
  confirm: ConfirmFn
  toast: ToastApi
}) {
  const add = useAddSubProjectDiagram()
  const update = useUpdateSubProjectDiagram()
  const remove = useRemoveSubProjectDiagram()

  // RIC-191: canEdit=false = subprojeto bloqueado para o usuario da sessao (default true).
  const canEdit = sp.canEdit !== false

  const [selId, setSelId] = useState<string | 'new' | null>(null)
  const [view, setView] = useState<'code' | 'preview'>('code')
  const [form, setForm] = useState<DiagramForm>({ name: '', content: '', format: 'mermaid' })

  const savedGroups = useMemo(() => {
    const map = new Map<string, SubProjectDiagramDto[]>()
    for (const d of diagrams) {
      const key = d.format?.trim() || NO_GROUP
      if (!map.has(key)) map.set(key, [])
      map.get(key)!.push(d)
    }
    return Array.from(map.entries()).sort(([a], [b]) => a.localeCompare(b, 'pt-BR'))
  }, [diagrams])

  const startFromTemplate = (t: PromptTemplateDto) => {
    setForm({ name: '', content: t.content, format: 'mermaid' })
    setView('code')
    setSelId('new')
  }
  const selectItem = (d: SubProjectDiagramDto) => {
    setForm({ name: d.name, content: d.content, format: d.format })
    setView('code')
    setSelId(d.id)
  }

  const saving = add.isPending || update.isPending
  const canSave = form.name.trim().length > 0 && form.content.trim().length > 0 && form.format.trim().length > 0 && !saving

  const save = async () => {
    if (!canSave) return
    const payload = { name: form.name.trim(), content: form.content, format: form.format.trim() }
    try {
      const updated = selId === 'new'
        ? await add.mutateAsync({ id: sp.id, payload })
        : await update.mutateAsync({ id: sp.id, diagramId: selId as string, payload })
      setSp(updated)
      const match = (updated.diagrams ?? []).find((d) => d.name === payload.name && d.format === payload.format)
      setSelId(match?.id ?? null)
      toast.success('Diagrama salvo', `"${payload.name}" foi ${selId === 'new' ? 'criado' : 'atualizado'}.`)
    } catch {/* interceptor */}
  }

  const del = async (d: SubProjectDiagramDto) => {
    const ok = await confirm({
      title: 'Remover diagrama?',
      message: <>O diagrama <b>{d.name}</b> sera removido. Deseja continuar?</>,
      confirmLabel: 'Remover', cancelLabel: 'Cancelar', tone: 'danger',
    })
    if (!ok) return
    try {
      const updated = await remove.mutateAsync({ id: sp.id, diagramId: d.id })
      setSp(updated)
      if (selId === d.id) setSelId(null)
      toast.success('Diagrama removido', `"${d.name}" saiu do subprojeto.`)
    } catch {
      toast.error('Falha ao remover', 'Tente novamente em instantes.')
    }
  }

  const isMermaid = form.format.trim().toLowerCase() === 'mermaid'
  const previewNode = isMermaid
    ? <MermaidPreview code={form.content} />
    : <div className="smd-preview"><p className="smd-empty">Preview disponivel apenas para o formato <code className="mono">mermaid</code>.</p></div>

  return (
    <div className="pt-layout">
      <div className="pt-list-panel panel">
        <SectionTitle icon="fa-shapes">Modelos (prompt_templates)</SectionTitle>
        <TemplatePicker templates={templates} onPick={(t) => { if (canEdit) startFromTemplate(t) }} />

        {diagrams.length > 0 && (
          <>
            <div className="dd-sep" style={{ margin: '10px 8px 2px' }} />
            <SectionTitle icon="fa-list">Cadastrados ({diagrams.length})</SectionTitle>
            <div className="pt-list" style={{ flex: '1 1 auto', minHeight: 0, overflowY: 'auto' }}>
              {savedGroups.map(([name, items]) => (
                <div key={name} className="pt-group">
                  <div className="pt-group-head"><i className="fa-solid fa-layer-group"></i> <span>{name}</span> <span className="pt-group-count">{items.length}</span></div>
                  {items.map((d) => (
                    <div key={d.id} className={`pt-row${selId === d.id ? ' active' : ''}`} onClick={() => selectItem(d)}>
                      <span className="pt-ic"><i className="fa-solid fa-diagram-project"></i></span>
                      <div className="pt-meta"><b>{d.name}</b><small className="pt-scope">{d.format}</small></div>
                      <PoActions className="row-actions">
                        <PoButton className="btn-mini ghost xs u-t-failed" title={canEdit ? 'Remover' : 'Apenas o Administrador Global pode editar'} onClick={(e) => { e.stopPropagation(); void del(d) }} disabled={!canEdit}><i className="fa-solid fa-trash"></i></PoButton>
                      </PoActions>
                    </div>
                  ))}
                </div>
              ))}
            </div>
          </>
        )}
      </div>

      <div className="pt-detail-panel panel">
        {selId === null ? (
          <div className="u-empty-cell">Escolha um modelo, clique num diagrama cadastrado ou em "Em branco".</div>
        ) : (
          <div className="u-col u-gap-12" style={{ padding: '12px' }}>
            <div className="u-row u-gap-12">
              <div className="u-flex-1 u-col u-gap-4">
                <label className="form-label">Nome *</label>
                <PoInput className="form-input" value={form.name} placeholder="Ex.: Arquitetura" onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} disabled={!canEdit} />
              </div>
              <div className="u-minw-140 u-col u-gap-4">
                <label className="form-label">Formato *</label>
                <PoInput className="form-input" list="spd-fmt-list" value={form.format} placeholder="mermaid" onChange={(e) => setForm((f) => ({ ...f, format: e.target.value }))} disabled={!canEdit} />
                <datalist id="spd-fmt-list"><option value="mermaid" /></datalist>
              </div>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Conteudo *</label>
              <CodeEditor value={form.content} onChange={(v) => setForm((f) => ({ ...f, content: v }))} view={view} onView={setView} fileLabel={`${form.name || 'diagrama'}.${isMermaid ? 'mmd' : 'txt'}`} preview={previewNode} placeholder={DIAGRAM_PLACEHOLDER} disabled={!canEdit} />
            </div>
            <div className="u-row u-justify-end u-gap-6">
              {selId !== 'new' && <PoButton className="btn-mini ghost u-t-failed" onClick={() => { const d = diagrams.find((x) => x.id === selId); if (d) void del(d) }} disabled={!canEdit} title={canEdit ? undefined : 'Apenas o Administrador Global pode editar'}><i className="fa-solid fa-trash"></i> Remover</PoButton>}
              <PoButton className="btn-mini brand" onClick={() => void save()} disabled={!canSave || !canEdit} title={canEdit ? undefined : 'Apenas o Administrador Global pode editar'}>
                {saving ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
