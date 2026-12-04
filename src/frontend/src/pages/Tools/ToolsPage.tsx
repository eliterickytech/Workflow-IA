import { PoButton, PoBadge, PoBreadcrumb, PoSelect, PoInput, PoTextarea } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// ToolsPage — catálogo de tools (coleção tools) no padrão da tela de efetividade dos hooks.
// As tools são agrupadas pelo servidor MCP que as serve (calculado pela API), com filtro por
// servidor e por agente (combos), grade paginada, KPIs que respeitam o filtro e, por tool, o visualizar (olho) com o que faz, quando é
// usada, um exemplo, por quem é utilizada e quem está invocando. O texto é editável no formulário;
// "por quem" vem dos agentes, skills e workflows que referenciam a tool; "quem está invocando" sai
// da auditoria do gateway MCP (meramente informativo).
import { useMemo, useState } from 'react'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Modal } from '../../components/ui/Modal'
import { Gauge } from '../../components/charts/Charts'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateTool,
  useDeleteTool,
  useToolInvokers,
  useTools,
  useUpdateTool,
} from '../../hooks/useTools'
import type { CreateToolPayload, ToolDto } from '../../types/api'

/** Grupo das tools que nenhum servidor MCP cadastrado anuncia. */
const NO_SERVER_GROUP = 'Sem servidor'
const ALL = 'Todos'
const PAGE_SIZE = 15

function toolGroup(t: ToolDto) {
  return t.serverName?.trim() || NO_SERVER_GROUP
}

function agentsOf(t: ToolDto) {
  return t.usedBy?.agents ?? []
}

function isUsed(t: ToolDto) {
  return agentsOf(t).length > 0 || (t.usedBy?.skills.length ?? 0) > 0
}

/** Tem o guia completo: o que faz, quando é usada e exemplo. */
function isDocumented(t: ToolDto) {
  return !!t.content?.trim() && !!t.whenToUse?.trim() && !!t.example?.trim()
}

function label(t: ToolDto) {
  return t.displayName || t.name
}

function shortText(text: string | undefined | null, max = 90) {
  const line = (text ?? '').trim().split('\n')[0] ?? ''
  return line.length > max ? `${line.slice(0, max)}…` : line
}

function namesPreview(names: string[], max = 2) {
  if (names.length <= max) return names.join(', ')
  return `${names.slice(0, max).join(', ')} +${names.length - max}`
}

function GuideSection({ title, text, empty }: { title: string; text?: string | null; empty: string }) {
  const value = text?.trim()
  return (
    <div>
      <label className="form-label">{title}</label>
      {value
        ? <p style={{ margin: 0, whiteSpace: 'pre-wrap' }}>{value}</p>
        : <p className="muted u-italic" style={{ margin: 0 }}>{empty}</p>}
    </div>
  )
}

function fmtWhen(iso: string) {
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
}

/** Quem chamou a tool de fato pelo gateway MCP na janela recente. Meramente informativo. */
function InvokersSection({ tool }: { tool: ToolDto }) {
  const { data, isLoading, isError } = useToolInvokers(tool.id)
  return (
    <div>
      <label className="form-label">Quem está invocando</label>
      {isLoading && <p className="muted" style={{ margin: 0 }}><i className="fa-solid fa-circle-notch fa-spin"></i> Carregando…</p>}
      {isError && <p className="muted u-italic" style={{ margin: 0 }}>Não foi possível consultar as chamadas recentes.</p>}
      {data && data.invokers.length === 0 && (
        <p className="muted u-italic" style={{ margin: 0 }}>
          Nenhuma chamada pelo gateway MCP nos últimos {data.windowDays} dias.
        </p>
      )}
      {data && data.invokers.length > 0 && (
        <div className="u-col u-gap-4">
          <div className="muted u-fs-12">
            {data.totalCalls} {data.totalCalls === 1 ? 'chamada' : 'chamadas'} nos últimos {data.windowDays} dias
            {data.truncated && ' (parcial)'}
          </div>
          <ul style={{ margin: 0, paddingLeft: 18 }}>
            {data.invokers.map((i) => (
              <li key={i.actorUserId || i.actorEmail}>
                <b>{i.actorEmail || i.actorUserId}</b>
                <span className="muted u-fs-12">
                  {' '}· {i.calls} {i.calls === 1 ? 'chamada' : 'chamadas'}
                  {i.failures > 0 && <> · {i.failures} com falha</>}
                  {' '}· última em {fmtWhen(i.lastCallAt)}
                </span>
                {i.gatewayTools.length > 0 && (
                  <div className="mono u-fs-12 muted">{i.gatewayTools.join(', ')}</div>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
      <div className="form-hint" style={{ marginTop: 6 }}>
        <i className="fa-solid fa-circle-info"></i> Meramente informativo: chamadas que passaram pelo gateway MCP
        da API e ficaram na auditoria. Mostra o usuário dono da sessão; o agente que fez a chamada não é registrado.
      </div>
    </div>
  )
}

function ToolInfoModal({ tool, onClose, onEdit }: { tool: ToolDto; onClose: () => void; onEdit: () => void }) {
  const agents = agentsOf(tool)
  const skills = tool.usedBy?.skills ?? []
  const workflows = tool.usedBy?.workflows ?? []
  const used = isUsed(tool)
  const missing = 'Não cadastrado. Edite a tool para preencher.'

  return (
    <Modal
      title={label(tool)}
      icon="fa-eye"
      width="w-620"
      onClose={onClose}
      closeOnScrim
      footer={
        <>
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>Fechar</PoButton>
          {tool.canEdit !== false && (
            <PoButton type="button" className="btn-mini brand" onClick={onEdit}>
              <i className="fa-solid fa-pen"></i> Editar
            </PoButton>
          )}
        </>
      }
    >
      <div className="u-col u-gap-14">
        <div className="u-row u-gap-8 u-wrap u-items-center">
          <code className="mono">{tool.name}</code>
          <span className="chip soft">{toolGroup(tool)}</span>
          <PoBadge className="pill">{used ? 'Em uso' : 'Sem uso'}</PoBadge>
        </div>

        <GuideSection title="O que faz" text={tool.content} empty="Sem descrição cadastrada." />
        <GuideSection title="Quando é usado" text={tool.whenToUse} empty={missing} />
        <GuideSection title="Exemplo" text={tool.example} empty={missing} />

        <div>
          <label className="form-label">Por quem é utilizado</label>
          {!used && workflows.length === 0 && (
            <p className="muted u-italic" style={{ margin: 0 }}>
              Nenhum agente, skill ou workflow usa esta tool no escopo atual.
            </p>
          )}

          {agents.length > 0 && (
            <div className="u-col u-gap-4" style={{ marginBottom: 10 }}>
              <div className="muted u-fs-12">Agentes ({agents.length})</div>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                {agents.map((a) => {
                  const how = [
                    a.direct ? 'atribuída direto ao agente' : null,
                    a.viaSkills.length > 0
                      ? `pela skill ${a.viaSkills.join(', ')}`
                      : null,
                  ].filter(Boolean).join(' · ')
                  return (
                    <li key={a.id}>
                      <b>{a.displayName || a.name}</b>
                      {a.displayName && a.displayName !== a.name && <> <span className="mono u-fs-12 muted">{a.name}</span></>}
                      <span className="muted u-fs-12"> · {how}</span>
                    </li>
                  )
                })}
              </ul>
            </div>
          )}

          {skills.length > 0 && (
            <div className="u-col u-gap-4" style={{ marginBottom: 10 }}>
              <div className="muted u-fs-12">Skills ({skills.length})</div>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                {skills.map((s) => (
                  <li key={s.id}>
                    <span className="mono">{s.name}</span>
                    <span className="muted u-fs-12"> · {s.link === 'mcp' ? 'vínculo MCP da skill' : 'citada nas instruções da skill'}</span>
                  </li>
                ))}
              </ul>
            </div>
          )}

          {workflows.length > 0 && (
            <div className="u-col u-gap-4">
              <div className="muted u-fs-12">Workflows ({workflows.length})</div>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                {workflows.map((w) => (
                  <li key={w.id}>
                    <b>{w.name}</b>
                    <span className="muted u-fs-12"> · pelo step de {w.agents.join(', ')}</span>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>

        <div className="form-hint">
          <i className="fa-solid fa-circle-info"></i> Calculado do cadastro do escopo atual: agentes com a tool
          atribuída ou com uma skill que a usa, as skills que apontam para ela ou a citam, e os workflows com
          step desses agentes.
        </div>

        <InvokersSection tool={tool} />
      </div>
    </Modal>
  )
}

/** Tela de cadastro do catálogo de Tools (coleção tools), agrupada pelo servidor MCP. */
export function ToolsPage() {
  const { data: tools, isFetching, isLoading, isError } = useTools()
  const create = useCreateTool()
  const update = useUpdateTool()
  const del = useDeleteTool()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<ToolDto | null | undefined>(undefined)
  const [infoTool, setInfoTool] = useState<ToolDto | null>(null)
  const [search, setSearch] = useState('')
  const [group, setGroup] = useState<string>(ALL)
  const [agentFilter, setAgentFilter] = useState<string>(ALL)
  const [page, setPage] = useState(1)
  const onFilterChange = (fn: () => void) => { fn(); setPage(1) }
  const isModalOpen = editing !== undefined
  const all = useMemo(() => tools ?? [], [tools])

  // Grupos que existem no catálogo; "Sem servidor" por último.
  const groups = useMemo(() => {
    const names = [...new Set(all.map(toolGroup))]
    names.sort((a, b) => {
      if (a === NO_SERVER_GROUP) return 1
      if (b === NO_SERVER_GROUP) return -1
      return a.localeCompare(b, 'pt-BR')
    })
    return names
  }, [all])

  const activeGroup = group === ALL || groups.includes(group) ? group : ALL

  // Agentes que usam alguma tool do catálogo, para o combo.
  const agentOptions = useMemo(() => {
    const byId = new Map<string, string>()
    all.forEach((t) => agentsOf(t).forEach((a) => byId.set(a.id, a.displayName || a.name)))
    return [...byId.entries()].sort((a, b) => a[1].localeCompare(b[1], 'pt-BR'))
  }, [all])

  const activeAgent = agentFilter === ALL || agentOptions.some(([id]) => id === agentFilter) ? agentFilter : ALL

  const inGroup = useMemo(
    () => all.filter((t) =>
      (activeGroup === ALL || toolGroup(t) === activeGroup) &&
      (activeAgent === ALL || agentsOf(t).some((a) => a.id === activeAgent))),
    [all, activeGroup, activeAgent],
  )

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase()
    const rows = !q
      ? inGroup
      : inGroup.filter((t) =>
        t.name.toLowerCase().includes(q) ||
        (t.displayName ?? '').toLowerCase().includes(q) ||
        (t.content ?? '').toLowerCase().includes(q) ||
        agentsOf(t).some((a) => a.name.toLowerCase().includes(q) || a.displayName.toLowerCase().includes(q)))
    return [...rows].sort((a, b) => {
      const ga = toolGroup(a)
      const gb = toolGroup(b)
      if (ga !== gb) return groups.indexOf(ga) - groups.indexOf(gb)
      return label(a).localeCompare(label(b), 'pt-BR')
    })
  }, [inGroup, search, groups])

  // KPIs saem das tools do grupo filtrado: com "Todos", batem com o catálogo inteiro.
  const totals = useMemo(() => {
    const used = inGroup.filter(isUsed).length
    const agentIds = new Set(inGroup.flatMap((t) => agentsOf(t).map((a) => a.id)))
    const documented = inGroup.filter(isDocumented).length
    const onlyContent = inGroup.filter((t) => !isDocumented(t) && !!t.content?.trim()).length
    return {
      total: inGroup.length,
      used,
      unused: inGroup.length - used,
      agents: agentIds.size,
      documented,
      onlyContent,
      blank: inGroup.length - documented - onlyContent,
      documentedPct: inGroup.length > 0 ? Math.round((100 * documented) / inGroup.length) : 0,
      servers: new Set(inGroup.map(toolGroup).filter((g) => g !== NO_SERVER_GROUP)).size,
    }
  }, [inGroup])

  const scope = activeGroup === ALL ? 'catálogo' : activeGroup

  const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE))
  const pageSafe = Math.min(page, totalPages)
  const pageRows = filtered.slice((pageSafe - 1) * PAGE_SIZE, pageSafe * PAGE_SIZE)

  const onDelete = async (t: ToolDto) => {
    const name = label(t)
    const ok = await confirm({
      title: 'Desativar tool?',
      message: <>A tool <b>{name}</b> será desativada. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(t.id)
      toast.success('Tool desativada', `"${name}" saiu do catálogo.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb"><li>Orquestração</li><li>Tools</li></PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Tools</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            {isFetching && (
              <div className="page-head-meta"><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</div>
            )}
            <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
              <i className="fa-solid fa-plus"></i> Novo tool
            </PoButton>
          </div>
        </div>
      </div>

      <div className="kpi-row">
        <KpiCard icon="fa-screwdriver-wrench" className="brand kpi-hero">
          <div className="stat-kicker">Tools · {scope}</div>
          <div className="stat-value u-fs-40">{totals.total}</div>
          <div className="stat-delta">
            {totals.servers} {totals.servers === 1 ? 'servidor MCP' : 'servidores MCP'}
          </div>
        </KpiCard>

        <StatCard kicker="Em uso" value={String(totals.used)} sub="usadas por agente ou skill" icon="fa-plug-circle-check" iconColor="var(--st-done)" />

        <StatCard kicker="Sem uso" value={String(totals.unused)} sub="nenhum agente nem skill usa" icon="fa-moon" iconColor="var(--st-cancel)" />

        <StatCard kicker="Agentes" value={String(totals.agents)} sub="agentes que usam alguma tool do grupo" icon="fa-robot" iconColor="var(--wf-middle)" />

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Guia de uso · {scope}</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={totals.documentedPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{totals.documentedPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{totals.documented}</b>
                <small>completas</small>
              </div>
              <div>
                <b className="u-t-retry">{totals.onlyContent}</b>
                <small>só descrição</small>
              </div>
              <div>
                <b className="u-t-failed">{totals.blank}</b>
                <small>sem texto</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </div>

      <Panel
        title="Por tool"
        sub={`· ${scope} · ${filtered.length} ${filtered.length === 1 ? 'tool' : 'tools'}`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={activeGroup} onChange={(e) => onFilterChange(() => setGroup(e.target.value))} aria-label="Servidor MCP">
              <option value={ALL}>Todos os servidores</option>
              {groups.map((g) => <option key={g} value={g}>{g}</option>)}
            </PoSelect>
            <PoSelect className="crud-select" value={activeAgent} onChange={(e) => onFilterChange(() => setAgentFilter(e.target.value))} aria-label="Agente">
              <option value={ALL}>Todos os agentes</option>
              {agentOptions.map(([id, name]) => <option key={id} value={id}>{name}</option>)}
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput value={search} onChange={(e) => onFilterChange(() => setSearch(e.target.value))} placeholder="Buscar tool ou agente…" />
            </div>
          </div>
        }
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar as tools. A API está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Tool</th>
                  <th>Grupo</th>
                  <th>MCP</th>
                  <th>Agentes</th>
                  <th className="ta-r">Skills</th>
                  <th className="ta-r">Workflows</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {pageRows.map((t) => {
                  const agents = agentsOf(t)
                  const skills = t.usedBy?.skills.length ?? 0
                  const workflows = t.usedBy?.workflows.length ?? 0
                  return (
                    <tr key={t.id}>
                      <td>
                        <b>{label(t)}</b>
                        <div className="mono u-fs-12 muted">{t.name}</div>
                        {t.content && <div className="muted u-fs-12">{shortText(t.content)}</div>}
                      </td>
                      <td className="muted u-fs-12">{toolGroup(t)}</td>
                      <td className="muted u-fs-12">{t.serverName?.trim() || NO_SERVER_GROUP}</td>
                      <td className="u-fs-12" title={agents.map((a) => a.displayName || a.name).join(', ')}>
                        {agents.length > 0
                          ? <><b>{agents.length}</b> <span className="muted">· {namesPreview(agents.map((a) => a.displayName || a.name))}</span></>
                          : <span className="muted u-italic">sem uso</span>}
                      </td>
                      <td className="ta-r">{skills > 0 ? skills : <span className="muted">0</span>}</td>
                      <td className="ta-r">{workflows > 0 ? workflows : <span className="muted">0</span>}</td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton
                            title="Visualizar: o que faz, quando é usado, exemplo, por quem é utilizado e quem está invocando"
                            aria-label={`Visualizar a tool ${t.name}`}
                            onClick={() => setInfoTool(t)}
                          >
                            <i className="fa-solid fa-eye"></i>
                          </PoButton>
                          {t.canEdit !== false && (
                            <PoButton title="Editar" aria-label={`Editar a tool ${t.name}`} onClick={() => setEditing(t)}>
                              <i className="fa-solid fa-pen"></i>
                            </PoButton>
                          )}
                          <PoButton
                            title={t.canEdit === false ? 'Apenas o Administrador Global pode editar' : 'Desativar'}
                            className="danger"
                            onClick={() => void onDelete(t)}
                            disabled={t.canEdit === false}
                          >
                            <i className="fa-solid fa-trash"></i>
                          </PoButton>
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
                {filtered.length === 0 && (
                  <tr>
                    <td colSpan={7}>
                      <div className="empty-state">
                        <i className="fa-solid fa-screwdriver-wrench"></i> {search ? 'Nenhuma tool encontrada.' : 'Nenhuma tool cadastrada.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}
        {!isLoading && !isError && (
          <div className="crud-pager">
            <span className="muted">
              Mostrando {pageRows.length} de {filtered.length}
            </span>
            <div className="pager-ctrls">
              <PoButton disabled={pageSafe <= 1} onClick={() => setPage(pageSafe - 1)} aria-label="Página anterior">
                <i className="fa-solid fa-chevron-left"></i>
              </PoButton>
              {Array.from({ length: totalPages }, (_, i) => i + 1).map((n) => (
                <PoButton key={n} className={n === pageSafe ? 'active' : ''} onClick={() => setPage(n)}>
                  {n}
                </PoButton>
              ))}
              <PoButton disabled={pageSafe >= totalPages} onClick={() => setPage(pageSafe + 1)} aria-label="Próxima página">
                <i className="fa-solid fa-chevron-right"></i>
              </PoButton>
            </div>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> O grupo é o servidor MCP que anuncia a tool. &quot;Por quem é
          utilizado&quot; sai do cadastro: agentes com a tool atribuída ou com uma skill que a usa, e os workflows
          com step desses agentes. O olho (visualizar) mostra o que a tool faz, quando é usada, um exemplo e quem
          está invocando a tool pelo gateway MCP.
        </div>
      </Panel>

      {infoTool && (
        <ToolInfoModal
          tool={infoTool}
          onClose={() => setInfoTool(null)}
          onEdit={() => {
            setEditing(infoTool)
            setInfoTool(null)
          }}
        />
      )}

      {isModalOpen && (
        <ToolFormModal
          tool={editing}
          pending={create.isPending || update.isPending}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload })
              else await create.mutateAsync(payload)
              setEditing(undefined)
              toast.success(isEdit ? 'Tool atualizada' : 'Tool criada', `"${payload.name}" foi salvo.`)
            } catch {
              toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
            }
          }}
        />
      )}
    </div>
  )
}

function ToolFormModal({
  tool,
  pending,
  onClose,
  onSave,
}: {
  tool: ToolDto | null
  pending: boolean
  onClose: () => void
  onSave: (payload: CreateToolPayload) => void
}) {
  const isEdit = !!tool
  // RIC-191: canEdit=false = item bloqueado para o usuario da sessao (default true).
  const canEdit = !tool || tool.canEdit !== false
  const [name, setName] = useState(tool?.name ?? '')
  const [displayName, setDisplayName] = useState(tool?.displayName ?? '')
  const [content, setContent] = useState(tool?.content ?? '')
  const [whenToUse, setWhenToUse] = useState(tool?.whenToUse ?? '')
  const [example, setExample] = useState(tool?.example ?? '')

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!name.trim() || !canEdit) return
    onSave({
      name: name.trim(),
      displayName: displayName.trim() || null,
      content: content.trim() || null,
      // string vazia limpa o campo; null manteria o valor gravado
      whenToUse: whenToUse.trim(),
      example: example.trim(),
    })
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-620" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar tool · ${tool?.displayName || tool?.name}` : 'Novo tool'}
            {!canEdit && (
              <span className="chip soft" title="Apenas o Administrador Global pode editar">Somente leitura</span>
            )}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>
        <div className="modal-body u-col u-gap-14">
          <div className="u-col u-gap-4">
            <label className="form-label">Identificador *</label>
            <PoInput className="form-input mono" value={name} onChange={(e) => setName(e.target.value)} placeholder="ex.: orchestrator_db_read" autoFocus required disabled={!canEdit} />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">Nome de exibição</label>
            <PoInput className="form-input" value={displayName} onChange={(e) => setDisplayName(e.target.value)} placeholder="Rótulo amigável" disabled={!canEdit} />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">O que faz</label>
            <PoTextarea className="form-input" rows={4} value={content} onChange={(e) => setContent(e.target.value)} placeholder="O que a ferramenta faz e o que devolve." disabled={!canEdit} />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">Quando é usado</label>
            <PoTextarea className="form-input" rows={3} value={whenToUse} onChange={(e) => setWhenToUse(e.target.value)} placeholder="Em que situação o agente recorre a ela." disabled={!canEdit} />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">Exemplo</label>
            <PoTextarea className="form-input" rows={3} value={example} onChange={(e) => setExample(e.target.value)} placeholder="Um caso concreto de uso, com os parâmetros." disabled={!canEdit} />
          </div>
          <div className="form-hint">
            <i className="fa-solid fa-circle-info"></i> O grupo (servidor MCP) e &quot;por quem é utilizado&quot; não se
            editam aqui: saem do cadastro dos servidores MCP, dos agentes e das skills.
          </div>
        </div>
        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={pending}>Cancelar</PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={pending || !name.trim() || !canEdit} title={canEdit ? undefined : 'Apenas o Administrador Global pode editar'}>
            {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando...</> : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
