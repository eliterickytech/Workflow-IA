import { PoBreadcrumb, PoButtonGroup, PoButton, PoSelect, PoInput, PoBadge, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// Servidores MCP — catálogo de servidores e das tools que cada um anuncia, no padrão das telas
// de catálogo (Tools, Efetividade dos hooks): KPIs do cadastro, filtro por situação em chips,
// tabela e visualizador lateral. Habilitar e "Validar catálogo" rodam o catálogo da API no
// backend; o editor de configuração segue em tela própria (lista <-> editor).
// Backend: /api/mcp/servers (+ /{id}/activate e /{id}/tools).
import { useMemo, useState } from 'react'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Modal } from '../../components/ui/Modal'
import { Gauge } from '../../components/charts/Charts'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useActivateMcpServer,
  useAddMcpTool,
  useCreateMcpServer,
  useDeactivateMcpServer,
  useMcpServers,
  useMcpImplementations,
  useRemoveMcpTool,
  useSetMcpToolEnabled,
  useUpdateMcpServer,
} from '../../hooks/useMcpServers'
import { useAuth } from '../../lib/auth'
import type { McpServerDto } from '../../types/api'

const TRANSPORTS = ['StreamableHttp']

// RIC-189: categoria de catalogo — Shared (global) vs ProjectSpecialist (instancia
// por projeto). O vinculo efetivo a um projeto continua sendo feito a parte (RIC-87).
// Personal: cada usuario chama com o proprio token (Configuracao pessoal > MCPs).
const CATEGORIES = [
  { value: 'Shared', label: 'Compartilhado' },
  { value: 'ProjectSpecialist', label: 'Especialista (por projeto)' },
  { value: 'Personal', label: 'Pessoal (token de cada usuário)' },
]

const CATEGORY_CHIP: Record<string, { label: string; icon: string; title: string }> = {
  Shared: { label: 'Compartilhado', icon: 'fa-globe', title: 'Utilitário global, visível a todos os projetos' },
  ProjectSpecialist: { label: 'Especialista', icon: 'fa-user-gear', title: 'Instância/credencial por projeto' },
  Personal: { label: 'Pessoal', icon: 'fa-user-lock', title: 'Cada usuário usa o próprio token, cadastrado em Configuração pessoal > MCPs' },
}

const categoryChip = (c: string) => CATEGORY_CHIP[c] ?? CATEGORY_CHIP.Shared

// RIC-201: requisitos de aplicabilidade (`namespace:valor`). Vazio = universal:
// o servidor e entregue a qualquer usuario. Com requisito, so vai para quem tem
// a capacidade correspondente configurada (tracker, repositorio, projeto...).
const parseRequires = (text: string) =>
  text.split('\n').map((l) => l.trim()).filter(Boolean)

const STATUS_OPTIONS = ['Todos', 'Ativos', 'Inativos'] as const
type StatusFilter = (typeof STATUS_OPTIONS)[number]

const READ_ONLY_HINT = 'Apenas o Administrador Global pode editar'

const enabledTools = (s: McpServerDto) => s.tools.filter((t) => t.isEnabled).length

/** Saúde do servidor no cadastro: ativo anunciando tool habilitada, ativo sem tool útil ou inativo. */
function health(s: McpServerDto): 'ok' | 'empty' | 'off' {
  if (!s.isActive) return 'off'
  return enabledTools(s) > 0 ? 'ok' : 'empty'
}

const HEALTH_LABEL = { ok: 'ativo', empty: 'ativo sem tools', off: 'inativo' } as const

function endpointOf(s: McpServerDto) {
  return s.serverUrl || s.command || '—'
}

function ServerAvatar({ server, large }: { server: McpServerDto; large?: boolean }) {
  const color = server.isActive ? 'var(--tt-primary)' : 'var(--st-cancel)'
  return (
    <span className={`crud-av${large ? ' lg' : ''}`} style={{ background: color }}>
      <i className="fa-solid fa-plug"></i>
    </span>
  )
}

type View = { mode: 'list' } | { mode: 'edit'; server: McpServerDto } | { mode: 'new' }

export function McpServersPage() {
  const [view, setView] = useState<View>({ mode: 'list' })
  const back = () => setView({ mode: 'list' })

  if (view.mode === 'edit') return <McpServerEditor server={view.server} onBack={back} />
  if (view.mode === 'new') return <McpServerEditor server={null} onBack={back} />
  return (
    <McpServersList
      onEdit={(s) => setView({ mode: 'edit', server: s })}
      onNew={() => setView({ mode: 'new' })}
    />
  )
}

// ----------------------------------------------------------------------------

function McpServersList({ onEdit, onNew }: { onEdit: (s: McpServerDto) => void; onNew: () => void }) {
  const { isAdmin } = useAuth()
  const { data: servers, isFetching, isLoading, isError } = useMcpServers()
  const deactivate = useDeactivateMcpServer()
  const activate = useActivateMcpServer()
  const confirm = useConfirm()
  const toast = useToast()
  const [q, setQ] = useState('')
  const [category, setCategory] = useState('')
  const [status, setStatus] = useState<StatusFilter>('Todos')
  const [viewingId, setViewingId] = useState<string | null>(null)

  const all = useMemo(() => servers ?? [], [servers])
  const viewing = viewingId ? all.find((s) => s.id === viewingId) ?? null : null

  const rows = useMemo(() => {
    const ql = q.trim().toLowerCase()
    return all
      .filter((s) => !category || s.category === category)
      .filter((s) => status === 'Todos' || (status === 'Ativos' ? s.isActive : !s.isActive))
      .filter((s) =>
        !ql ||
        s.name.toLowerCase().includes(ql) ||
        endpointOf(s).toLowerCase().includes(ql) ||
        s.tools.some((t) => t.name.toLowerCase().includes(ql)))
      .sort((a, b) => Number(b.isActive) - Number(a.isActive) || a.name.localeCompare(b.name, 'pt-BR'))
  }, [all, q, category, status])

  // KPIs do catálogo inteiro: o filtro mexe na tabela, não no retrato do cadastro.
  const totals = useMemo(() => {
    const active = all.filter((s) => s.isActive)
    const ok = all.filter((s) => health(s) === 'ok').length
    const empty = all.filter((s) => health(s) === 'empty').length
    return {
      total: all.length,
      active: active.length,
      inactive: all.length - active.length,
      tools: all.reduce((n, s) => n + s.tools.length, 0),
      toolsEnabled: all.reduce((n, s) => n + enabledTools(s), 0),
      specialists: all.filter((s) => s.category === 'ProjectSpecialist').length,
      personal: all.filter((s) => s.category === 'Personal').length,
      restricted: all.filter((s) => (s.requires ?? []).length > 0).length,
      ok,
      empty,
      healthPct: active.length > 0 ? Math.round((100 * ok) / active.length) : 0,
    }
  }, [all])

  const runHandshake = (s: McpServerDto, mode: 'activate' | 'test') => {
    const before = s.tools.length
    activate.mutate(s.id, {
      onSuccess: (updated) => {
        const added = updated.tools.length - before
        const detail = `"${updated.name}" anuncia ${updated.tools.length} tools${added > 0 ? ` (${added} novas)` : ''}.`
        if (mode === 'activate') toast.success('Servidor habilitado', `${detail} Catálogo reconciliado.`)
        else toast.success('Catálogo validado', detail)
      },
      onError: () =>
        toast.error(
          mode === 'activate' ? 'Falha ao habilitar' : 'Falha ao validar o catálogo',
          'Verifique a configuração do servidor e tente novamente.',
        ),
    })
  }

  const handleDeactivate = async (s: McpServerDto) => {
    const ok = await confirm({
      title: 'Desativar servidor MCP?',
      message: <>O servidor <b>{s.name}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    deactivate.mutate(s.id, {
      onSuccess: () => toast.success('Servidor desativado', `"${s.name}" não está mais disponível.`),
      onError: () => toast.error('Falha ao desativar', 'Tente novamente em instantes.'),
    })
  }

  const pendingId = activate.isPending ? activate.variables : undefined

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Integrações</li>
          <li>Servidores MCP</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Servidores MCP</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            <PoButtonGroup className="u-row u-gap-6 u-wrap" role="group" aria-label="Filtrar por situação">
              {STATUS_OPTIONS.map((o) => (
                <PoButton
                  key={o}
                  type="button"
                  className={`chip${status === o ? ' chip-on' : ''}`}
                  onClick={() => setStatus(o)}
                >
                  {status === o && <i className="fa-solid fa-check"></i>} {o}
                </PoButton>
              ))}
            </PoButtonGroup>
            {isFetching && (
              <div className="page-head-meta"><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</div>
            )}
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={onNew}>
                <i className="fa-solid fa-plus"></i> Novo servidor
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row">
        <KpiCard icon="fa-plug" className="brand kpi-hero">
          <div className="stat-kicker">Servidores MCP · catálogo</div>
          <div className="stat-value u-fs-40">{totals.total}</div>
          <div className="stat-delta">
            {totals.active} {totals.active === 1 ? 'ativo' : 'ativos'} · {totals.inactive} {totals.inactive === 1 ? 'inativo' : 'inativos'}
          </div>
        </KpiCard>

        <StatCard kicker="Ativos" value={String(totals.active)} sub="entregues pelo gateway /mcp" icon="fa-plug-circle-check" iconColor="var(--st-done)" />

        <StatCard kicker="Tools anunciadas" value={String(totals.tools)} sub={`${totals.toolsEnabled} habilitadas para os agentes`} icon="fa-screwdriver-wrench" iconColor="var(--tt-primary)" />

        <StatCard kicker="Especialistas" value={String(totals.specialists)} sub={`instância por projeto · ${totals.personal} pessoais · ${totals.total - totals.specialists - totals.personal} compartilhados`} icon="fa-user-gear" iconColor="var(--wf-middle)" />

        <StatCard kicker="Com requisito" value={String(totals.restricted)} sub="entregues só a quem tem a capacidade" icon="fa-filter" iconColor="var(--st-retry)" />

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Saúde · servidores ativos</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={totals.healthPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{totals.healthPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{totals.ok}</b>
                <small>com tools</small>
              </div>
              <div>
                <b className="u-t-retry">{totals.empty}</b>
                <small>sem tools</small>
              </div>
              <div>
                <b className="u-t-cancel">{totals.inactive}</b>
                <small>inativos</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </div>

      <Panel
        title="Por servidor"
        sub={`· ${status === 'Todos' ? 'catálogo' : status.toLowerCase()} · ${rows.length} ${rows.length === 1 ? 'servidor' : 'servidores'}`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={category} onChange={(e) => setCategory(e.target.value)} aria-label="Categoria">
              <option value="">Todas as categorias</option>
              {CATEGORIES.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput value={q} onChange={(e) => setQ(e.target.value)} placeholder="Buscar servidor, endpoint ou tool…" />
            </div>
          </div>
        }
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar os servidores MCP. A API está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Servidor</th>
                  <th>Categoria</th>
                  <th>Aplicabilidade</th>
                  <th>Transporte</th>
                  <th>Endpoint MCP</th>
                  <th className="ta-r">Tools</th>
                  <th>Situação</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((s) => {
                  const h = health(s)
                  const readOnly = s.canEdit === false
                  const busy = pendingId === s.id
                  return (
                    <tr key={s.id} className={h !== 'ok' ? 'row-warn' : undefined}>
                      <td>
                        <div className="crud-agent">
                          <ServerAvatar server={s} />
                          <div>
                            <b>{s.name}</b>
                            <small className="agent-id">{s.id}</small>
                          </div>
                        </div>
                      </td>
                      <td>
                        <span className="model-chip" title={categoryChip(s.category).title}>
                          <i className={`fa-solid ${categoryChip(s.category).icon}`}></i>{' '}
                          {categoryChip(s.category).label}
                        </span>
                      </td>
                      <td>
                        {(s.requires ?? []).length === 0 ? (
                          <span className="muted u-fs-12">universal</span>
                        ) : (
                          <span className="model-chip mono" title="Entregue apenas a usuários com estas capacidades">
                            {(s.requires ?? []).join(' + ')}
                          </span>
                        )}
                      </td>
                      <td><span className="model-chip">{s.transport}</span></td>
                      <td className="muted u-fs-12 mono">{endpointOf(s)}</td>
                      <td className="ta-r mono" title={`${enabledTools(s)} habilitadas de ${s.tools.length}`}>
                        {enabledTools(s)}<span className="muted">/{s.tools.length}</span>
                      </td>
                      <td>
                        <span className={`dot-status ${s.isActive ? 'on' : 'off'}`}>{HEALTH_LABEL[h]}</span>
                      </td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton
                            title="Visualizar"
                            aria-label={`Visualizar o servidor ${s.name}`}
                            onClick={() => setViewingId(s.id)}
                          >
                            <i className="fa-solid fa-eye"></i>
                          </PoButton>
                          {isAdmin && (
                            <>
                              <PoButton title={readOnly ? `Somente leitura — ${READ_ONLY_HINT.toLowerCase()}` : 'Editar'} onClick={() => onEdit(s)}>
                                <i className={`fa-solid ${readOnly ? 'fa-file-lines' : 'fa-pen'}`}></i>
                              </PoButton>
                              <PoButton
                                title={readOnly ? READ_ONLY_HINT : s.isActive ? 'Validar catálogo (catálogo da API)' : 'Habilitar (roda o catálogo da API)'}
                                aria-label={s.isActive ? `Validar catálogo de ${s.name}` : `Habilitar ${s.name}`}
                                onClick={() => runHandshake(s, s.isActive ? 'test' : 'activate')}
                                disabled={activate.isPending || readOnly}
                              >
                                <i className={`fa-solid ${busy ? 'fa-circle-notch fa-spin' : s.isActive ? 'fa-plug-circle-bolt' : 'fa-power-off'}`}></i>
                              </PoButton>
                              {s.isActive && (
                                <PoButton
                                  title={readOnly ? READ_ONLY_HINT : 'Desativar'}
                                  className="danger"
                                  onClick={() => void handleDeactivate(s)}
                                  disabled={readOnly}
                                >
                                  <i className="fa-solid fa-trash"></i>
                                </PoButton>
                              )}
                            </>
                          )}
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={8}>
                      <div className="empty-state">
                        <i className="fa-solid fa-plug"></i>{' '}
                        {all.length === 0 ? 'Nenhum servidor MCP cadastrado.' : 'Nenhum servidor encontrado com estes filtros.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Os agentes recebem as tools pelo gateway <span className="mono">/mcp</span>,
          como <span className="mono">mcp__peoplebudget__{'{servidor}'}__{'{tool}'}</span>. Habilitar e &quot;Validar catálogo&quot; rodam
          a descoberta C# (sem testar credenciais do fornecedor): tools novas entram habilitadas e nada é removido.
        </div>
      </Panel>

      {viewing && (
        <McpServerInfoModal
          server={viewing}
          canAct={isAdmin && viewing.canEdit !== false}
          isAdmin={isAdmin}
          testing={pendingId === viewing.id}
          onClose={() => setViewingId(null)}
          onTest={() => runHandshake(viewing, viewing.isActive ? 'test' : 'activate')}
          onEdit={() => {
            setViewingId(null)
            onEdit(viewing)
          }}
        />
      )}
    </div>
  )
}

function McpServerInfoModal({
  server,
  canAct,
  isAdmin,
  testing,
  onClose,
  onTest,
  onEdit,
}: {
  server: McpServerDto
  canAct: boolean
  isAdmin: boolean
  testing: boolean
  onClose: () => void
  onTest: () => void
  onEdit: () => void
}) {
  const h = health(server)
  const enabled = enabledTools(server)
  const tools = [...server.tools].sort((a, b) => Number(b.isEnabled) - Number(a.isEnabled) || a.name.localeCompare(b.name))
  const args = server.args ?? []
  const envKeys = Object.keys(server.environment ?? {})

  return (
    <Modal
      title={server.name}
      icon="fa-plug"
      width="w-620"
      onClose={onClose}
      closeOnScrim
      footer={
        <>
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>Fechar</PoButton>
          {isAdmin && (
            <>
              <PoButton type="button" className="btn-mini" onClick={onTest} disabled={!canAct || testing} title={canAct ? undefined : READ_ONLY_HINT}>
                {testing
                  ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Testando…</>
                  : server.isActive
                    ? <><i className="fa-solid fa-plug-circle-bolt"></i> Validar catálogo</>
                    : <><i className="fa-solid fa-power-off"></i> Habilitar</>}
              </PoButton>
              <PoButton type="button" className="btn-mini brand" onClick={onEdit}>
                <i className={`fa-solid ${server.canEdit === false ? 'fa-file-lines' : 'fa-pen'}`}></i>{' '}
                {server.canEdit === false ? 'Ver cadastro' : 'Editar'}
              </PoButton>
            </>
          )}
        </>
      }
    >
      <div className="u-row u-gap-8 u-wrap u-items-center">
        <span className={`dot-status ${server.isActive ? 'on' : 'off'}`}>{HEALTH_LABEL[h]}</span>
        <span className="chip soft">{categoryChip(server.category).label}</span>
        <span className="model-chip">{server.transport}</span>
        {(server.requires ?? []).length === 0
          ? <PoBadge className="pill">universal</PoBadge>
          : <span className="model-chip mono">{(server.requires ?? []).join(' + ')}</span>}
      </div>

      <div>
        <label className="form-label">Endpoint MCP</label>
        <div className="mono u-fs-12">{endpointOf(server)}</div>
        {args.length > 0 && <div className="mono u-fs-12 muted">{args.join(' ')}</div>}
        {envKeys.length > 0 && (
          <div className="muted u-fs-12">Variáveis de ambiente: <span className="mono">{envKeys.join(', ')}</span></div>
        )}
      </div>

      <div>
        <label className="form-label">Tools anunciadas · {enabled} de {server.tools.length} habilitadas</label>
        {tools.length === 0 ? (
          <p className="muted u-italic" style={{ margin: 0 }}>
            Nenhuma tool cadastrada. {server.isActive ? 'Teste a conexão para rodar o catálogo da API.' : 'Habilite o servidor para descobrir as tools.'}
          </p>
        ) : (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Tool</th>
                  <th>Situação</th>
                </tr>
              </thead>
              <tbody>
                {tools.map((t) => (
                  <tr key={t.id}>
                    <td>
                      <span className="mono">{t.name}</span>
                      {t.description && <div className="muted u-fs-12">{t.description}</div>}
                    </td>
                    <td>
                      <span className={`dot-status ${t.isEnabled ? 'on' : 'off'}`}>{t.isEnabled ? 'habilitada' : 'desabilitada'}</span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        )}
      </div>

      <div className="form-hint">
        <i className="fa-solid fa-circle-info"></i> Tool desabilitada não chega aos agentes. A credencial não fica no
        servidor: cada pessoa cadastra a sua em Configuração pessoal &gt; Integrações.
      </div>
    </Modal>
  )
}

// ----------------------------------------------------------------------------

interface ToolDraft { id?: string; name: string; description: string; isEnabled: boolean }

function McpServerEditor({ server, onBack }: { server: McpServerDto | null; onBack: () => void }) {
  const isNew = server === null
  // RIC-191: canEdit=false = servidor bloqueado para o usuario da sessao (default true).
  const canEdit = !server || server.canEdit !== false
  const createServer = useCreateMcpServer()
  const updateServer = useUpdateMcpServer()
  const addTool = useAddMcpTool()
  const removeTool = useRemoveMcpTool()
  const setToolEnabled = useSetMcpToolEnabled()
  const toast = useToast()

  const [name, setName] = useState(server?.name ?? '')
  const [transport, setTransport] = useState('StreamableHttp')
  const implementations = useMcpImplementations()
  const [connectorKey, setConnectorKey] = useState(server?.command?.split('}:')[1] ?? (server?.command === '{ORCHESTRATOR_NATIVE}' ? 'orchestrator' : server?.name ?? ''))
  const [category, setCategory] = useState(server?.category ?? 'Shared')
  const [requiresText, setRequiresText] = useState((server?.requires ?? []).join('\n'))
  const serverUrl = '/mcp'
  const [envText, setEnvText] = useState(
    Object.entries(server?.environment ?? {}).map(([k, v]) => `${k}=${v}`).join('\n'),
  )

  const [authMode, setAuthMode] = useState(server?.auth?.mode ?? 'none')
  const authHeader = server?.auth?.header ?? 'Authorization'
  const authScheme = server?.auth?.scheme ?? 'Bearer'
  const authEncoding = 'raw'
  const [authFallback, setAuthFallback] = useState(server?.auth?.fallbackIntegration ?? '')
  const [authHelpUrl, setAuthHelpUrl] = useState(server?.auth?.helpUrl ?? '')

  const originalTools = useMemo<ToolDraft[]>(
    () => (server?.tools ?? []).map((t) => ({ id: t.id, name: t.name, description: t.description, isEnabled: t.isEnabled })),
    [server],
  )
  const [tools, setTools] = useState<ToolDraft[]>(originalTools)
  const [newToolName, setNewToolName] = useState('')
  const [newToolDesc, setNewToolDesc] = useState('')

  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)


  const addToolDraft = () => {
    const n = newToolName.trim()
    if (!n) return
    if (tools.some((t) => t.name.toLowerCase() === n.toLowerCase())) {
      setError(`Tool '${n}' já está na lista.`)
      return
    }
    setError(null)
    setTools((ts) => [...ts, { name: n, description: newToolDesc.trim(), isEnabled: true }])
    setNewToolName('')
    setNewToolDesc('')
  }

  const removeToolDraft = (idx: number) => setTools((ts) => ts.filter((_, i) => i !== idx))

  const toggleToolDraft = (idx: number) =>
    setTools((ts) => ts.map((t, i) => (i === idx ? { ...t, isEnabled: !t.isEnabled } : t)))

  const parseEnv = () => {
    const env: Record<string, string> = {}
    for (const line of envText.split('\n')) {
      const t = line.trim()
      if (!t) continue
      const i = t.indexOf('=')
      if (i <= 0) continue
      env[t.slice(0, i).trim()] = t.slice(i + 1).trim()
    }
    return env
  }

  const handleSave = async () => {
    if (!canEdit) return
    if (!name.trim()) { setError('Nome é obrigatório.'); return }
    const implementation = implementations.data?.find(item => item.key === connectorKey)
    if (!implementation) { setError('Selecione uma implementação disponível.'); return }
    setError(null)
    setSaving(true)
    try {
      const payload = {
        name: name.trim(),
        transport,
        serverUrl,
        command: implementation.command,
        args: [],
        environment: parseEnv(),
        category,
        requires: parseRequires(requiresText),
        auth: authMode === 'userToken'
          ? {
              mode: 'userToken',
              envVar: null,
              header: authHeader,
              scheme: authScheme,
              encoding: authEncoding,
              fallbackIntegration: authFallback.trim() || null,
              helpUrl: authHelpUrl.trim() || null,
            }
          : { mode: 'none' },
      }

      let serverId = server?.id ?? ''
      if (isNew) {
        const created = await createServer.mutateAsync(payload)
        serverId = created.id
        for (const t of tools) {
          await addTool.mutateAsync({ id: serverId, payload: { name: t.name, description: t.description, isEnabled: t.isEnabled } })
        }
      } else {
        await updateServer.mutateAsync({ id: serverId, payload })
        // diff de tools: removidas, novas e toggles de habilitacao
        const localIds = new Set(tools.filter((t) => t.id).map((t) => t.id!))
        for (const orig of originalTools) {
          if (orig.id && !localIds.has(orig.id)) {
            await removeTool.mutateAsync({ id: serverId, toolId: orig.id })
          }
        }
        for (const t of tools) {
          if (!t.id) {
            await addTool.mutateAsync({ id: serverId, payload: { name: t.name, description: t.description, isEnabled: t.isEnabled } })
            continue
          }
          const orig = originalTools.find((o) => o.id === t.id)
          if (orig && orig.isEnabled !== t.isEnabled) {
            await setToolEnabled.mutateAsync({ id: serverId, toolId: t.id, isEnabled: t.isEnabled })
          }
        }
      }
      toast.success(isNew ? 'Servidor criado' : 'Servidor atualizado', `"${payload.name}" foi salvo.`)
      onBack()
    } catch (e) {
      const err = e as { response?: { data?: { message?: string; detail?: string } } }
      const msg = err.response?.data?.message ?? err.response?.data?.detail ?? 'Falha ao salvar o servidor MCP.'
      setError(msg)
      toast.error('Falha ao salvar', msg)
    } finally {
      setSaving(false)
    }
  }

  const enabledCount = tools.filter((t) => t.isEnabled).length

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Integrações</li>
          <li className="u-pointer" onClick={onBack}>Servidores MCP</li>
          <li>{isNew ? 'Novo servidor' : server?.name}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            {server ? <ServerAvatar server={server} large /> : (
              <span className="crud-av lg" style={{ background: 'var(--tt-primary)' }}><i className="fa-solid fa-plug"></i></span>
            )}{' '}
            {isNew ? 'Novo servidor MCP' : server?.name}
            {!canEdit && (
              <span className="chip soft" title={READ_ONLY_HINT}>Somente leitura</span>
            )}
          </h1>
          <div className="exec-actions">
            <PoButton className="btn-mini ghost" onClick={onBack} disabled={saving}>Cancelar</PoButton>
            <PoButton className="btn-mini brand" onClick={handleSave} disabled={saving || !canEdit} title={canEdit ? undefined : READ_ONLY_HINT}>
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

      <Panel title="Configuração">
        <div className="form-grid">
          <div className="fld"><label>Nome *</label><PoInput className="ctl" value={name} onChange={(e) => setName(e.target.value)} placeholder="Ex.: jira" disabled={!canEdit} /></div>
          <div className="fld">
            <label>Transporte</label>
            <PoSelect className="ctl" value={transport} onChange={(e) => setTransport(e.target.value)} disabled={!canEdit}>
              {TRANSPORTS.map((t) => <option key={t} value={t}>{t}</option>)}
            </PoSelect>
          </div>
          <div className="fld">
            <label>Categoria</label>
            <PoSelect className="ctl" value={category} onChange={(e) => setCategory(e.target.value)} disabled={!canEdit}>
              {CATEGORIES.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
            </PoSelect>
          </div>
          <div className="fld"><label>Implementação</label><PoSelect className="ctl" value={connectorKey} onChange={(e) => setConnectorKey(e.target.value)} disabled={!canEdit || !isNew}>
            <option value="">Selecione</option>
            {(implementations.data ?? []).map(item => <option key={item.key} value={item.key}>{item.key}</option>)}
          </PoSelect></div>
          <div className="fld"><label>Endpoint do Portal</label><PoInput className="ctl mono" value={serverUrl} readOnly /></div>
          <div className="fld">
            <label>Credencial</label>
            <PoSelect
              className="ctl"
              value={authMode}
              onChange={(e) => {
                setAuthMode(e.target.value)
                if (e.target.value === 'userToken') setCategory('Personal')
                else if (category === 'Personal') setCategory('Shared')
              }}
              disabled={!canEdit}
            >
              <option value="none">Não pede token</option>
              <option value="userToken">Token de cada usuário</option>
            </PoSelect>
          </div>
          <div className="fld">
            <p className="form-hint">
              O cadastro diz como o token chega ao servidor, nunca qual é. Cada usuário cadastra o seu em
              Configuração pessoal &gt; MCPs; ele fica cifrado no banco e é lido de lá a cada chamada.
              Sem token, o servidor não é chamado.
            </p>
          </div>
          {authMode === 'userToken' && (
            <>
              <div className="fld"><p className="form-hint">O conector aplica a autenticacao exigida pelo servico.</p></div>
              <div className="fld"><label>Sem token próprio, usar a integração</label><PoInput className="ctl mono" value={authFallback} onChange={(e) => setAuthFallback(e.target.value)} placeholder="azure-devops" disabled={!canEdit} /></div>
              <div className="fld"><label>Onde gerar o token</label><PoInput className="ctl mono" value={authHelpUrl} onChange={(e) => setAuthHelpUrl(e.target.value)} placeholder="https://..." disabled={!canEdit} /></div>
            </>
          )}
          <div className="fld col-2"><label>Opções do conector (KEY=VALUE por linha)</label><PoTextarea className="ctl mono" rows={3} value={envText} onChange={(e) => setEnvText(e.target.value)} placeholder={'DATADOG_SITE=datadoghq.com'} spellCheck={false} disabled={!canEdit} /></div>
          <div className="fld col-2">
            <label>
              Aplicabilidade{' '}
              <span className="form-hint">
                (um requisito por linha, formato <b>namespace:valor</b>; vazio = vale para todos)
              </span>
            </label>
            <PoTextarea
              className="ctl mono"
              rows={3}
              value={requiresText}
              onChange={(e) => setRequiresText(e.target.value)}
              placeholder={'tracker:jira\nrepository:azuredevops'}
              spellCheck={false}
              disabled={!canEdit}
            />
            <small className="muted">
              Requisitos do mesmo namespace são alternativas (vale qualquer um); namespaces diferentes são todos exigidos.
            </small>
          </div>
        </div>
      </Panel>

      <div className="u-mt-12">
        <Panel title="Tools" sub={`· ${enabledCount} de ${tools.length} habilitadas`}>
          {tools.length === 0 && <div className="empty-state"><i className="fa-solid fa-screwdriver-wrench"></i> Nenhuma tool. Adicione abaixo.</div>}
          {tools.map((t, i) => (
            <div key={t.id ?? `new-${i}`} className="sub-row">
              <span className="crud-av" style={{ background: t.isEnabled ? 'var(--st-done)' : 'var(--st-cancel)' }}><i className="fa-solid fa-wrench"></i></span>
              <div style={{ flex: 1, minWidth: 0 }}>
                <b className={`mono${t.isEnabled ? '' : ' muted'}`}>{t.name}</b>
                {t.description && <small className="muted block">{t.description}</small>}
              </div>
              {!t.id && <span className="ver-chip">nova</span>}
              <label className="u-row u-gap-4" title={canEdit ? 'Tool desmarcada não chega aos agentes' : READ_ONLY_HINT} style={{ cursor: canEdit ? 'pointer' : 'not-allowed' }}>
                <PoCheckbox type="checkbox" checked={t.isEnabled} onChange={() => toggleToolDraft(i)} disabled={!canEdit} />
                <small className="muted">habilitada</small>
              </label>
              <PoButton className="row-x" title={canEdit ? 'Remover' : READ_ONLY_HINT} onClick={() => removeToolDraft(i)} disabled={!canEdit}><i className="fa-solid fa-xmark"></i></PoButton>
            </div>
          ))}

          <div className="u-row u-gap-6 u-wrap u-items-start u-mt-8">
            <PoInput
              className="ctl mono"
              style={{ flex: '1 1 160px', minWidth: 0 }}
              value={newToolName}
              onChange={(e) => setNewToolName(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); addToolDraft() } }}
              placeholder="nome_da_tool"
              disabled={!canEdit}
            />
            <PoInput
              className="ctl"
              style={{ flex: '2 1 220px', minWidth: 0 }}
              value={newToolDesc}
              onChange={(e) => setNewToolDesc(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); addToolDraft() } }}
              placeholder="Descrição (opcional)"
              disabled={!canEdit}
            />
            <PoButton className="btn-mini ghost" onClick={addToolDraft} disabled={!newToolName.trim() || !canEdit}>
              <i className="fa-solid fa-plus"></i> Adicionar tool
            </PoButton>
          </div>
          <div className="panel-mini-foot">
            <i className="fa-solid fa-circle-info"></i> As tools são gravadas ao salvar o servidor. Na lista, &quot;Testar
            conexão&quot; redescobre as tools pelo catálogo da API.
          </div>
        </Panel>
      </div>
    </div>
  )
}
