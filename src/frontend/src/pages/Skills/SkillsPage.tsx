import { PoBreadcrumb, PoButton, PoInput, PoSelect, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { useToast } from '../../components/feedback/Feedback'
import { useAuth } from '../../lib/auth'
import { renderMarkdownBody, splitFrontmatter } from '../../lib/markdown'
import { useProjects } from '../../hooks/useProjects'
import {
  SKILL_CATEGORIES,
  skillCategory,
  useCreateSkill,
  useDeleteSkill,
  useSkills,
  useUpdateSkill,
  type CreateSkillPayload,
  type SkillParameterPayload,
  type UpdateSkillPayload,
} from '../../hooks/useSkills'
import type { SkillDto } from '../../types/api'

const PARAM_TYPES = ['string', 'number', 'boolean', 'string[]', 'object']

/**
 * Skills — lista em grade de cards por categoria. Editar/criar abre uma TELA DE
 * DETALHE (não modal) com o SKILL.md, mostrando só a skill em edição/cadastro.
 */
export function SkillsPage() {
  const { data: skills, isFetching, isLoading } = useSkills()

  const create = useCreateSkill()
  const update = useUpdateSkill()
  const del = useDeleteSkill()
  const toast = useToast()

  const [editing, setEditing] = useState<SkillDto | null | undefined>(undefined)
  const [cat, setCat] = useState<string>('all')

  const all = useMemo(() => skills ?? [], [skills])

  const catCounts = useMemo(() => {
    const counts = new Map<string, number>()
    for (const s of all) {
      const label = skillCategory(s.category).label
      counts.set(label, (counts.get(label) ?? 0) + 1)
    }
    return SKILL_CATEGORIES
      .map((c) => ({ label: c.label, count: counts.get(c.label) ?? 0 }))
      .filter((c) => c.count > 0)
  }, [all])

  const shownCats = cat === 'all' ? catCounts.map((c) => c.label) : [cat]
  const byCat = (label: string) => all.filter((s) => skillCategory(s.category).label === label)

  const onSaved = async (payload: CreateSkillPayload | UpdateSkillPayload) => {
    const isEdit = !!editing
    try {
      if (editing) await update.mutateAsync({ id: editing.id, payload: payload as UpdateSkillPayload })
      else await create.mutateAsync(payload as CreateSkillPayload)
      setEditing(undefined)
      toast.success(isEdit ? 'Habilidade atualizada' : 'Habilidade criada', `"${payload.name}" foi salvo.`)
    } catch {
      toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
    }
  }

  // ── Tela de detalhe/edição (substitui a lista) ──
  if (editing !== undefined) {
    return (
      <SkillDetail
        skill={editing}
        pending={create.isPending || update.isPending || del.isPending}
        onCancel={() => setEditing(undefined)}
        onSave={onSaved}
      />
    )
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orquestração</li>
          <li>Habilidades</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Habilidades</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{all.length} registro{all.length !== 1 ? 's' : ''}</>}
            </div>
            <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
              <i className="fa-solid fa-plus"></i> Nova habilidade
            </PoButton>
          </div>
        </div>
      </div>

      <div className="filterbar">
        <PoButton
          className={`fb-seg cat-chip${cat === 'all' ? ' active' : ''}`}
          onClick={() => setCat('all')}
        >
          Todas <span className="cat-n">{all.length}</span>
        </PoButton>
        {catCounts.map((c) => (
          <PoButton
            key={c.label}
            className={`fb-seg cat-chip${cat === c.label ? ' active' : ''}`}
            onClick={() => setCat(c.label)}
          >
            {c.label} <span className="cat-n">{c.count}</span>
          </PoButton>
        ))}
      </div>

      {isLoading && <div className="u-empty-cell">Carregando…</div>}
      {!isLoading && all.length === 0 && <div className="u-empty-cell">Nenhuma habilidade cadastrada.</div>}

      {!isLoading && shownCats.map((label) => (
        <div key={label} className="skill-cat-block">
          <div className="sm-sec-head">{label}</div>
          <div className="skill-card-grid">
            {byCat(label).map((s) => {
              const c = skillCategory(s.category)
              return (
                <div className="skill-card" key={s.id}>
                  <div className="skill-card-top">
                    <span className="skill-ic" style={{ background: c.color }}>
                      <i className="fa-solid fa-bolt"></i>
                    </span>
                    <div style={{ minWidth: 0, flex: 1 }}>
                      <b style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{s.displayName || s.name}</b>
                      <small className="skill-id">{s.name}{s.isActive ? '' : ' · inativa'}</small>
                    </div>
                    <PoButton
                      className="skill-edit"
                      title={s.canEdit === false ? 'Somente leitura — apenas o Administrador Global pode editar' : 'Editar'}
                      onClick={() => setEditing(s)}
                    >
                      <i className={`fa-solid ${s.canEdit === false ? 'fa-eye' : 'fa-pen'}`}></i>
                    </PoButton>
                  </div>
                  {s.description && (
                    <div className="muted u-fs-11" style={{ marginBottom: 10, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                      {s.description}
                    </div>
                  )}
                  <div className="skill-card-foot">
                    <span className="skill-meta">
                      <i className="fa-solid fa-sliders"></i> {s.parameters?.length ?? 0} params
                    </span>
                    <span className="skill-meta">{c.label}</span>
                  </div>
                </div>
              )
            })}
          </div>
        </div>
      ))}
    </div>
  )
}

function slugify(s: string): string {
  return s.normalize('NFD').replace(/[̀-ͯ]/g, '')
    .toLowerCase().trim()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}

// ═══════════════════════════════════════════════════════════════════════════
// Tela de detalhe/edição de uma skill (SKILL.md). Sem botão de editar/desativar
// — só Cancelar + Salvar. Desativação via toggle Ativo. Metadados no rodapé.
// ═══════════════════════════════════════════════════════════════════════════

interface DetailProps {
  skill: SkillDto | null
  pending: boolean
  onCancel: () => void
  onSave: (payload: CreateSkillPayload | UpdateSkillPayload) => void
}

function SkillDetail({ skill, pending, onCancel, onSave }: DetailProps) {
  const isEdit = !!skill
  // RIC-191: canEdit=false = item bloqueado para o usuario da sessao (default true).
  const canEdit = !skill || skill.canEdit !== false
  const { user, isGlobalAdmin } = useAuth()

  const [displayName, setDisplayName] = useState(skill?.displayName ?? '')
  const [description, setDescription] = useState(skill?.description ?? '')
  const [category, setCategory] = useState<number>(
    skill ? skillCategory(skill.category).value : SKILL_CATEGORIES[0].value,
  )
  const [content, setContent] = useState(skill?.content ?? `---\nname: \ndescription: \n---\n\n# `)
  const [isActive, setIsActive] = useState(skill?.isActive ?? true)
  // RIC-201/RIC-281: requisitos `namespace:valor` editados como texto separado por virgula.
  const [requiresText, setRequiresText] = useState((skill?.requires ?? []).join(', '))
  // RIC-281: projeto dono ('' = compartilhado). So o Administrador Global escolhe.
  const [projectId, setProjectId] = useState(skill?.projectId ?? '')
  const { data: projects } = useProjects()
  const [params, setParams] = useState<SkillParameterPayload[]>(() =>
    (skill?.parameters ?? []).map((p) => ({
      name: p.name,
      type: p.type,
      required: p.required,
      defaultValue: p.defaultValue ?? '',
      description: p.description ?? '',
    })),
  )
  const [mdView, setMdView] = useState<'code' | 'preview'>('code')

  const c = skillCategory(category)
  const canSave = displayName.trim().length > 0 && description.trim().length > 0 && category >= 1

  const addedBy = user?.displayName || user?.email || 'Você'
  const fmtDate = (d: Date) => d.toLocaleDateString('pt-BR', { day: 'numeric', month: 'short', year: 'numeric' })
  const createdOn = fmtDate(skill ? new Date(skill.createdAt) : new Date())
  const updatedOn = fmtDate(skill ? new Date(skill.updatedAt) : new Date())

  const title = displayName.trim() || skill?.displayName || skill?.name || 'Nova habilidade'

  const { fm, body } = useMemo(() => splitFrontmatter(content), [content])
  const previewHtml = useMemo(() => renderMarkdownBody(body), [body])
  const lineCount = useMemo(() => Math.max(1, content.split(/\r?\n/).length), [content])

  const addParam = () =>
    setParams((p) => [...p, { name: '', type: 'string', required: false, defaultValue: '', description: '' }])
  const updateParam = (i: number, patch: Partial<SkillParameterPayload>) =>
    setParams((p) => p.map((x, idx) => (idx === i ? { ...x, ...patch } : x)))
  const removeParam = (i: number) => setParams((p) => p.filter((_, idx) => idx !== i))

  const submit = () => {
    if (!canSave || !canEdit) return
    const cleanParams = params
      .filter((p) => p.name.trim() && p.type.trim())
      .map((p) => ({
        name: p.name.trim(),
        type: p.type.trim(),
        required: p.required,
        defaultValue: p.defaultValue?.trim() || null,
        description: p.description?.trim() || null,
      }))
    const requires = requiresText
      .split(',')
      .map((r) => r.trim().toLowerCase())
      .filter((r) => r.length > 0)
    const projectChanged = (skill?.projectId ?? '') !== projectId
    if (isEdit) {
      onSave({
        name: skill!.name, // slug estavel — nao editavel na tela
        displayName: displayName.trim(),
        description: description.trim(),
        category,
        content,
        isActive,
        parameters: cleanParams, // lista completa substitui a anterior
        requires,
        reassignProject: isGlobalAdmin && projectChanged,
        projectId: isGlobalAdmin && projectChanged ? (projectId || null) : undefined,
      })
    } else {
      onSave({
        name: slugify(displayName) || `skill-${displayName.length}`,
        displayName: displayName.trim(),
        description: description.trim(),
        category,
        content,
        parameters: cleanParams.length ? cleanParams : undefined,
        requires,
        projectId: isGlobalAdmin ? (projectId || null) : undefined,
      })
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orquestração</li>
          <li className="u-pointer" onClick={onCancel}>Habilidades</li>
          <li>{isEdit ? title : 'Nova habilidade'}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1 u-row u-items-center u-gap-10">
            <span className="skill-ic" style={{ background: c.color }}>
              <i className="fa-solid fa-bolt"></i>
            </span>
            {isEdit ? title : 'Nova habilidade'}
            {!canEdit && (
              <span className="chip soft" title="Apenas o Administrador Global pode editar">Somente leitura</span>
            )}
          </h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <PoButton type="button" className="btn-mini ghost" onClick={onCancel} disabled={pending}>
              Cancelar
            </PoButton>
            <PoButton type="button" className="btn-mini brand" onClick={submit} disabled={pending || !canSave || !canEdit}>
              {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
            </PoButton>
          </div>
        </div>
      </div>

      <Panel>
        <div className="u-col u-gap-14">
          <div className="u-grid-2 u-gap-12">
            <div className="u-col u-gap-4">
              <label className="form-label">Nome *</label>
              <PoInput
                className="form-input"
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="ex.: Jira Read"
                autoFocus
                disabled={!canEdit}
              />
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Categoria *</label>
              <PoSelect className="form-input" value={category} onChange={(e) => setCategory(Number(e.target.value))} disabled={!canEdit}>
                {SKILL_CATEGORIES.map((cc) => (
                  <option key={cc.value} value={cc.value}>{cc.label}</option>
                ))}
              </PoSelect>
            </div>
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Descrição *</label>
            <PoTextarea
              className="form-input"
              rows={2}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="O que esta habilidade faz…"
              disabled={!canEdit}
            />
          </div>

          {/* Status (Ativo) — desativação é feita aqui, não por botão. */}
          <div className="u-row u-items-center u-gap-10">
            <span className="label-caps">Status</span>
            <div
              className={`switch${isActive ? ' on' : ''}`}
              onClick={() => { if (canEdit) setIsActive((v) => !v) }}
              role="switch"
              aria-checked={isActive}
              title={canEdit ? (isActive ? 'Ativa' : 'Inativa') : 'Apenas o Administrador Global pode editar'}
              style={!canEdit ? { cursor: 'not-allowed', opacity: 0.6 } : undefined}
            >
              <div className="knob" />
            </div>
            <span className="u-fs-13">{isActive ? 'Ativa' : 'Inativa'}</span>
          </div>

          {/* RIC-281: escopo da skill. O projeto decide ONDE ela e projetada; o requisito decide
              PARA QUEM ela vale (ex.: tracker:jira so vai para projeto que declara Jira). */}
          <div className="u-grid-2 u-gap-12">
            <div className="u-col u-gap-4">
              <label className="form-label">Projeto dono</label>
              <PoSelect
                className="form-input"
                value={projectId}
                onChange={(e) => setProjectId(e.target.value)}
                disabled={!canEdit || !isGlobalAdmin}
                title={isGlobalAdmin ? undefined : 'Apenas o Administrador Global move skills entre projetos'}
              >
                <option value="">Compartilhada (todos os projetos)</option>
                {(projects ?? []).filter((p) => p.isActive).map((p) => (
                  <option key={p.id} value={p.id}>{p.name} ({p.slug})</option>
                ))}
              </PoSelect>
              <span className="form-hint">Compartilhada vale para todo projeto cujo requisito ela satisfaz; própria vale só para o projeto escolhido.</span>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Requisitos de aplicabilidade</label>
              <PoInput
                className="form-input mono"
                value={requiresText}
                onChange={(e) => setRequiresText(e.target.value)}
                placeholder="tracker:jira, repository:azuredevops"
                disabled={!canEdit}
              />
              <span className="form-hint">`namespace:valor` separados por vírgula. Vazio = universal. Mesmo namespace é OU; namespaces diferentes são E.</span>
            </div>
          </div>

          {/* Editor SKILL.md — toggle Editar (código) / Preview (renderizado). */}
          <div className="u-col u-gap-4">
            <label className="form-label"><i className="fa-solid fa-file-lines"></i> SKILL.md</label>
            <div className="smd">
              <div className="smd-toolbar">
                <span className="smd-file"><i className="fa-solid fa-file-code"></i> SKILL.md</span>
                <span className="smd-spacer" />
                <div className="smd-toggle">
                  <PoButton
                    type="button"
                    className={`smd-tg${mdView === 'code' ? ' active' : ''}`}
                    onClick={() => setMdView('code')}
                  >
                    <i className="fa-solid fa-code"></i> Editar
                  </PoButton>
                  <PoButton
                    type="button"
                    className={`smd-tg${mdView === 'preview' ? ' active' : ''}`}
                    onClick={() => setMdView('preview')}
                  >
                    <i className="fa-solid fa-eye"></i> Preview
                  </PoButton>
                </div>
              </div>

              {mdView === 'code' ? (
                <div className="smd-codewrap">
                  <div className="smd-gutter">
                    {Array.from({ length: lineCount }, (_, i) => <span key={i}>{i + 1}</span>)}
                  </div>
                  <PoTextarea
                    className="smd-code"
                    value={content}
                    onChange={(e) => setContent(e.target.value)}
                    disabled={!canEdit}
                    spellCheck={false}
                    placeholder={'---\nname: minha-skill\ndescription: ...\n---\n\n# Título\n\nInstruções da skill…'}
                  />
                </div>
              ) : (
                <div className="smd-preview">
                  {fm.length > 0 && (
                    <div className="md-fm">
                      {fm.map(([k, v]) => (
                        <div key={k}><span>{k}:</span> {v}</div>
                      ))}
                    </div>
                  )}
                  <div
                    dangerouslySetInnerHTML={{
                      __html: previewHtml || '<p class="smd-empty">Sem conteúdo para pré-visualizar.</p>',
                    }}
                  />
                </div>
              )}
            </div>
            <span className="form-hint">Definição da skill em markdown (frontmatter + instruções). É o que o agente lê.</span>
          </div>

          {/* Parâmetros de entrada — grid único para criação e edição. Vão para o
              prompt do agente (name:type) e os padrões são aplicados na chamada MCP. */}
          <div className="u-col u-gap-6">
            <div className="u-row u-items-center u-gap-8">
              <label className="form-label" style={{ margin: 0 }}>Parâmetros de entrada</label>
              <PoButton type="button" className="btn-mini brand" onClick={addParam} disabled={!canEdit}>
                <i className="fa-solid fa-plus"></i> Adicionar parâmetro
              </PoButton>
            </div>
            {params.length === 0 && <span className="muted u-fs-12 u-italic">Nenhum parâmetro.</span>}
            {params.map((p, i) => (
              <div key={i} className="u-row u-items-center u-gap-6 u-wrap">
                <PoInput
                  className="form-input mono"
                  style={{ flex: '1 1 130px', minWidth: 0 }}
                  placeholder="nome"
                  value={p.name}
                  onChange={(e) => updateParam(i, { name: e.target.value })}
                  disabled={!canEdit}
                />
                <PoSelect
                  className="crud-select"
                  value={p.type}
                  onChange={(e) => updateParam(i, { type: e.target.value })}
                  disabled={!canEdit}
                >
                  {PARAM_TYPES.map((t) => <option key={t} value={t}>{t}</option>)}
                </PoSelect>
                <PoInput
                  className="form-input"
                  style={{ flex: '1 1 120px', minWidth: 0 }}
                  placeholder="padrão (opcional)"
                  value={p.defaultValue ?? ''}
                  onChange={(e) => updateParam(i, { defaultValue: e.target.value })}
                  disabled={!canEdit}
                />
                <PoInput
                  className="form-input"
                  style={{ flex: '2 1 180px', minWidth: 0 }}
                  placeholder="descrição (opcional)"
                  value={p.description ?? ''}
                  onChange={(e) => updateParam(i, { description: e.target.value })}
                  disabled={!canEdit}
                />
                <label className="u-row u-items-center u-gap-4 u-fs-12" title="Obrigatório">
                  <PoCheckbox
                    type="checkbox"
                    checked={p.required}
                    onChange={(e) => updateParam(i, { required: e.target.checked })}
                    disabled={!canEdit}
                  />
                  obrig.
                </label>
                <PoButton type="button" className="btn-mini ghost xs u-t-failed" title="Remover" onClick={() => removeParam(i)} disabled={!canEdit}>
                  <i className="fa-solid fa-trash"></i>
                </PoButton>
              </div>
            ))}
            <span className="form-hint">
              Entram no prompt do agente (nome:tipo) e o valor padrão é aplicado automaticamente na execução.
            </span>
          </div>

          {/* Metadados (rodapé) */}
          <div className="skill-meta-foot">
            <div>
              <div className="label-caps">Adicionado por</div>
              <div className="u-fs-13">{addedBy}</div>
            </div>
            <div>
              <div className="label-caps">Criado em</div>
              <div className="u-fs-13">{createdOn}</div>
            </div>
            <div>
              <div className="label-caps">Atualizado em</div>
              <div className="u-fs-13">{updatedOn}</div>
            </div>
            <div>
              <div className="label-caps">Gatilho</div>
              <div className="u-fs-13">Automático</div>
            </div>
          </div>
        </div>
      </Panel>
    </div>
  )
}
