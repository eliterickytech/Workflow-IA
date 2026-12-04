import { PoBreadcrumb, PoButtonGroup, PoButton, PoInput, PoBadge, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// Provedores LLM — catálogo de provedores e dos modelos de cada um, no padrão das telas de
// catálogo (Tools, Servidores MCP): KPIs do cadastro, filtro em chips, tabela e visualizador
// lateral. A prontidão (chave de API ou CLI autenticada) é a do usuário da sessão, a mesma
// regra que habilita o disparo; "Testar conexão" re-sonda a CLI do provedor.
import { useMemo, useState } from 'react'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { Modal } from '../../components/ui/Modal'
import { Gauge } from '../../components/charts/Charts'
import { useToast } from '../../components/feedback/Feedback'
import {
  isProviderUsable,
  useLlmProviderReadiness,
  useLlmProviders,
  useReprobeLlmCli,
  useSetProviderModels,
} from '../../hooks/useLlmProviders'
import { useAuth } from '../../lib/auth'
import type { LlmChannel, LlmModelDto, LlmModelInput, LlmProviderDto, LlmProviderReadinessDto } from '../../types/api'

/** Linha em edicao: espelha o modelo do banco mais o estado local da tela. */
interface ModelRow {
  name: string
  displayName: string
  isEnabled: boolean
  isDefault: boolean
}

function toRows(models: LlmModelDto[]): ModelRow[] {
  return models.map((m) => ({
    name: m.name,
    displayName: m.displayName || m.name,
    isEnabled: m.isEnabled,
    isDefault: m.isDefault,
  }))
}

function toInput(rows: ModelRow[]): LlmModelInput[] {
  return rows.map((r) => ({
    name: r.name,
    displayName: r.displayName,
    isEnabled: r.isEnabled,
    isDefault: r.isDefault,
  }))
}

const FILTERS = ['Todos', 'Configurados', 'Pendentes'] as const
type Filter = (typeof FILTERS)[number]

const CHANNEL_LABEL: Record<LlmChannel, string> = {
  ApiKey: 'chave de API',
  Cli: 'CLI',
  None: 'indisponível',
}

const enabledModels = (p: LlmProviderDto) => p.models.filter((m) => m.isEnabled)
const defaultModel = (p: LlmProviderDto) => p.models.find((m) => m.isDefault && m.isEnabled)

/** Catálogo pronto: ao menos um modelo habilitado e um padrão marcado. */
const isConfigured = (p: LlmProviderDto) => enabledModels(p).length > 0 && !!defaultModel(p)

const fmtPrice = (v?: number | null) => (v == null ? '—' : `$${v.toLocaleString('en-US', { maximumFractionDigits: 2 })}`)

function ProviderAvatar({ provider }: { provider: LlmProviderDto }) {
  return (
    <span className="crud-av" style={{ background: isConfigured(provider) ? 'var(--tt-primary)' : 'var(--st-cancel)' }}>
      <i className={`fa-solid ${provider.icon || 'fa-microchip'}`}></i>
    </span>
  )
}

function ChannelStatus({ readiness }: { readiness?: LlmProviderReadinessDto }) {
  if (!readiness) return <span className="muted u-fs-12">—</span>
  const usable = isProviderUsable(readiness)
  return (
    <span className={`dot-status ${usable ? 'on' : 'off'}`} title={readiness.cliDetail ?? undefined}>
      {usable ? (readiness.apiKeyReady ? CHANNEL_LABEL.ApiKey : CHANNEL_LABEL.Cli) : CHANNEL_LABEL.None}
    </span>
  )
}

function cliLabel(readiness?: LlmProviderReadinessDto) {
  if (!readiness?.cliTool) return null
  if (!readiness.cliInstalled) return 'não instalada'
  if (readiness.cliAuthenticated === false) return 'sem login'
  if (readiness.cliAuthenticated === true) return 'autenticada'
  return 'instalada'
}

export function LlmProvidersPage() {
  const { isAdmin } = useAuth()
  const { data: providers, isLoading, isFetching, isError } = useLlmProviders()
  const readinessQuery = useLlmProviderReadiness()
  const reprobe = useReprobeLlmCli()
  const toast = useToast()
  const [editing, setEditing] = useState<LlmProviderDto | null>(null)
  const [viewingId, setViewingId] = useState<string | null>(null)
  const [filter, setFilter] = useState<Filter>('Todos')
  const [search, setSearch] = useState('')

  const all = useMemo(() => providers ?? [], [providers])
  const readinessById = useMemo(
    () => new Map((readinessQuery.data ?? []).map((r) => [r.providerId, r])),
    [readinessQuery.data],
  )
  const viewing = viewingId ? all.find((p) => p.id === viewingId) ?? null : null

  const rows = useMemo(() => {
    const q = search.trim().toLowerCase()
    return all
      .filter((p) => filter === 'Todos' || (filter === 'Configurados' ? isConfigured(p) : !isConfigured(p)))
      .filter((p) =>
        !q ||
        p.displayName.toLowerCase().includes(q) ||
        p.name.toLowerCase().includes(q) ||
        p.models.some((m) => m.name.toLowerCase().includes(q)))
  }, [all, filter, search])

  const totals = useMemo(() => {
    const readiness = readinessQuery.data ?? []
    const models = all.reduce((n, p) => n + p.models.length, 0)
    const enabled = all.reduce((n, p) => n + enabledModels(p).length, 0)
    const apiKey = readiness.filter((r) => r.apiKeyReady).length
    const cli = readiness.filter((r) => !r.apiKeyReady && isProviderUsable(r)).length
    const usable = apiKey + cli
    return {
      total: all.length,
      models,
      enabled,
      configured: all.filter(isConfigured).length,
      noDefault: all.filter((p) => p.models.length > 0 && !defaultModel(p)).length,
      priced: all.reduce((n, p) => n + p.models.filter((m) => m.inputCostPer1MUsd != null || m.outputCostPer1MUsd != null).length, 0),
      apiKey,
      cli,
      unavailable: readiness.length - usable,
      readyPct: readiness.length > 0 ? Math.round((100 * usable) / readiness.length) : 0,
    }
  }, [all, readinessQuery.data])

  const testConnection = (p: LlmProviderDto) => {
    reprobe.mutate(p.id, {
      onSuccess: (status) => {
        void readinessQuery.refetch()
        if (status.installed && status.authenticated !== false)
          toast.success('Conexão testada', `CLI de "${p.displayName}" ${status.authenticated ? 'autenticada' : 'instalada'}.`)
        else
          toast.error('CLI indisponível', status.detail || `A CLI de "${p.displayName}" não está pronta nesta máquina.`)
      },
      onError: () => toast.error('Falha ao testar a conexão', 'Tente novamente em instantes.'),
    })
  }

  const testingId = reprobe.isPending ? reprobe.variables : undefined

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Integrações</li>
          <li>Provedores LLM</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Provedores LLM</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            <PoButtonGroup className="u-row u-gap-6 u-wrap" role="group" aria-label="Filtrar provedores">
              {FILTERS.map((f) => (
                <PoButton
                  key={f}
                  type="button"
                  className={`chip${filter === f ? ' chip-on' : ''}`}
                  onClick={() => setFilter(f)}
                >
                  {filter === f && <i className="fa-solid fa-check"></i>} {f}
                </PoButton>
              ))}
            </PoButtonGroup>
            {isFetching && (
              <div className="page-head-meta"><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</div>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row">
        <KpiCard icon="fa-microchip" className="brand kpi-hero">
          <div className="stat-kicker">Provedores LLM · catálogo</div>
          <div className="stat-value u-fs-40">{totals.total}</div>
          <div className="stat-delta">
            {totals.models} {totals.models === 1 ? 'modelo cadastrado' : 'modelos cadastrados'}
          </div>
        </KpiCard>

        <StatCard kicker="Modelos habilitados" value={String(totals.enabled)} sub={`de ${totals.models} no catálogo`} icon="fa-toggle-on" iconColor="var(--st-done)" />

        <StatCard kicker="Configurados" value={String(totals.configured)} sub="com modelo padrão definido" icon="fa-circle-check" iconColor="var(--tt-primary)" />

        <StatCard kicker="Sem padrão" value={String(totals.noDefault)} sub="têm modelos, mas nenhum padrão" icon="fa-triangle-exclamation" iconColor="var(--st-failed)" />

        <StatCard kicker="Com preço" value={String(totals.priced)} sub="modelos com custo por 1M tokens" icon="fa-dollar-sign" iconColor="var(--wf-middle)" />

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Prontidão · você</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={totals.readyPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{totals.readyPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{totals.apiKey}</b>
                <small>chave de API</small>
              </div>
              <div>
                <b className="u-t-primary">{totals.cli}</b>
                <small>CLI</small>
              </div>
              <div>
                <b className="u-t-failed">{totals.unavailable}</b>
                <small>indisponíveis</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </div>

      <Panel
        title="Por provedor"
        sub={`· ${filter === 'Todos' ? 'catálogo' : filter.toLowerCase()} · ${rows.length} ${rows.length === 1 ? 'provedor' : 'provedores'}`}
        actions={
          <div className="crud-filters">
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Buscar provedor ou modelo…" />
            </div>
          </div>
        }
      >
        {isLoading && <TableSkeleton rows={4} cols={['user', 'text', 'text', 'chip', 'text', 'actions']} />}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar os provedores. A API está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Provedor</th>
                  <th>Modelos habilitados</th>
                  <th>Padrão</th>
                  <th>Canal para você</th>
                  <th>CLI</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((p) => {
                  const enabled = enabledModels(p)
                  const fallback = defaultModel(p)
                  const readiness = readinessById.get(p.id)
                  const cli = cliLabel(readiness)
                  return (
                    <tr key={p.id} className={isConfigured(p) ? undefined : 'row-warn'}>
                      <td>
                        <div className="crud-agent">
                          <ProviderAvatar provider={p} />
                          <div>
                            <b>{p.displayName}</b>
                            <small className="agent-id">{p.name}</small>
                          </div>
                        </div>
                      </td>
                      <td className="u-fs-12">
                        {p.models.length === 0
                          ? <span className="muted u-italic">nenhum modelo cadastrado</span>
                          : <><b>{enabled.length}</b> <span className="muted">de {p.models.length}</span></>}
                      </td>
                      <td className="u-fs-12">
                        {fallback
                          ? <span className="mono">{fallback.name}</span>
                          : p.models.length > 0
                            ? <span className="u-t-failed"><i className="fa-solid fa-triangle-exclamation"></i> sem padrão</span>
                            : <span className="muted">—</span>}
                      </td>
                      <td><ChannelStatus readiness={readiness} /></td>
                      <td className="u-fs-12">
                        {cli
                          ? <><span className="mono">{readiness?.cliTool}</span> <span className="muted">· {cli}</span></>
                          : <span className="muted">—</span>}
                      </td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton title="Visualizar" aria-label={`Visualizar o provedor ${p.displayName}`} onClick={() => setViewingId(p.id)}>
                            <i className="fa-solid fa-eye"></i>
                          </PoButton>
                          {readiness?.cliTool && (
                            <PoButton
                              title="Testar conexão (re-sonda a CLI)"
                              aria-label={`Testar conexão de ${p.displayName}`}
                              onClick={() => testConnection(p)}
                              disabled={reprobe.isPending}
                            >
                              <i className={`fa-solid ${testingId === p.id ? 'fa-circle-notch fa-spin' : 'fa-plug-circle-bolt'}`}></i>
                            </PoButton>
                          )}
                          {isAdmin && (
                            <PoButton title="Gerenciar modelos" aria-label={`Gerenciar modelos de ${p.displayName}`} onClick={() => setEditing(p)}>
                              <i className="fa-solid fa-sliders"></i>
                            </PoButton>
                          )}
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={6}>
                      <div className="empty-state">
                        <i className="fa-solid fa-microchip"></i>{' '}
                        {all.length === 0 ? 'Nenhum provedor cadastrado.' : 'Nenhum provedor encontrado com estes filtros.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Os modelos vivem no catálogo de cada provedor. Habilite os que a
          equipe pode usar e marque <b>um</b> como padrão: é ele que a execução usa quando ninguém escolhe. O canal é o
          seu: chave de API cadastrada tem precedência; sem ela, vale a CLI instalada e autenticada.
        </div>
      </Panel>

      {viewing && (
        <ProviderInfoModal
          provider={viewing}
          readiness={readinessById.get(viewing.id)}
          isAdmin={isAdmin}
          testing={testingId === viewing.id}
          onClose={() => setViewingId(null)}
          onTest={() => testConnection(viewing)}
          onEdit={() => {
            setViewingId(null)
            setEditing(viewing)
          }}
        />
      )}

      {editing && <ModelsModal provider={editing} onClose={() => setEditing(null)} />}
    </div>
  )
}

function ProviderInfoModal({
  provider,
  readiness,
  isAdmin,
  testing,
  onClose,
  onTest,
  onEdit,
}: {
  provider: LlmProviderDto
  readiness?: LlmProviderReadinessDto
  isAdmin: boolean
  testing: boolean
  onClose: () => void
  onTest: () => void
  onEdit: () => void
}) {
  const models = [...provider.models].sort(
    (a, b) => Number(b.isDefault) - Number(a.isDefault) || Number(b.isEnabled) - Number(a.isEnabled) || a.name.localeCompare(b.name),
  )
  const cli = cliLabel(readiness)

  return (
    <Modal
      title={provider.displayName}
      icon={provider.icon || 'fa-microchip'}
      width="w-620"
      onClose={onClose}
      closeOnScrim
      footer={
        <>
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>Fechar</PoButton>
          {readiness?.cliTool && (
            <PoButton type="button" className="btn-mini" onClick={onTest} disabled={testing}>
              {testing
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Testando…</>
                : <><i className="fa-solid fa-plug-circle-bolt"></i> Testar conexão</>}
            </PoButton>
          )}
          {isAdmin && (
            <PoButton type="button" className="btn-mini brand" onClick={onEdit}>
              <i className="fa-solid fa-sliders"></i> Gerenciar modelos
            </PoButton>
          )}
        </>
      }
    >
      <div className="u-row u-gap-8 u-wrap u-items-center">
        <code className="mono">{provider.name}</code>
        <PoBadge className="pill">{isConfigured(provider) ? 'configurado' : 'pendente'}</PoBadge>
        <ChannelStatus readiness={readiness} />
      </div>

      <div>
        <label className="form-label">Prontidão para você</label>
        {readiness ? (
          <ul style={{ margin: 0, paddingLeft: 18 }}>
            <li>Chave de API: {readiness.apiKeyReady ? <b className="u-t-done">cadastrada</b> : <span className="muted">não cadastrada</span>}</li>
            <li>
              CLI: {readiness.cliTool
                ? <><span className="mono">{readiness.cliTool}</span> <span className="muted">· {cli}</span></>
                : <span className="muted">o provedor não tem CLI</span>}
            </li>
            {readiness.cliDetail && <li className="muted u-fs-12">{readiness.cliDetail}</li>}
          </ul>
        ) : (
          <p className="muted u-italic" style={{ margin: 0 }}>Prontidão indisponível no momento.</p>
        )}
      </div>

      <div>
        <label className="form-label">Modelos · {enabledModels(provider).length} de {provider.models.length} habilitados</label>
        {models.length === 0 ? (
          <p className="muted u-italic" style={{ margin: 0 }}>Nenhum modelo cadastrado.</p>
        ) : (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Modelo</th>
                  <th>Situação</th>
                  <th className="ta-r" title="Custo por 1M tokens de entrada / saída">Entrada / saída (1M)</th>
                </tr>
              </thead>
              <tbody>
                {models.map((m) => (
                  <tr key={m.id || m.name}>
                    <td>
                      <span className="mono u-fs-12">{m.name}</span>
                      {m.isDefault && m.isEnabled && <> <span className="chip soft">padrão</span></>}
                      {m.maxTokens != null && <div className="muted u-fs-12">até {m.maxTokens.toLocaleString('pt-BR')} tokens</div>}
                    </td>
                    <td>
                      <span className={`dot-status ${m.isEnabled ? 'on' : 'off'}`}>{m.isEnabled ? 'habilitado' : 'desabilitado'}</span>
                    </td>
                    <td className="ta-r mono u-fs-12">{fmtPrice(m.inputCostPer1MUsd)} / {fmtPrice(m.outputCostPer1MUsd)}</td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        )}
      </div>
    </Modal>
  )
}

function ModelsModal({ provider, onClose }: { provider: LlmProviderDto; onClose: () => void }) {
  const [rows, setRows] = useState<ModelRow[]>(() => toRows(provider.models))
  const [newModel, setNewModel] = useState('')
  const save = useSetProviderModels()
  const toast = useToast()

  const enabledCount = rows.filter((r) => r.isEnabled).length
  const hasDefault = rows.some((r) => r.isEnabled && r.isDefault)
  // A mesma regra do backend, visivel aqui: com modelo habilitado, um tem de ser
  // o padrao. Bloquear no botao evita o round-trip so para receber a recusa.
  const blocked = enabledCount > 0 && !hasDefault

  const setEnabled = (name: string, isEnabled: boolean) =>
    setRows((prev) => prev.map((r) => (r.name === name ? { ...r, isEnabled, isDefault: isEnabled && r.isDefault } : r)))

  const setDefault = (name: string) =>
    setRows((prev) => prev.map((r) => ({ ...r, isDefault: r.name === name })))

  const remove = (name: string) => setRows((prev) => prev.filter((r) => r.name !== name))

  const add = () => {
    const name = newModel.trim()
    if (!name) return
    if (rows.some((r) => r.name.toLowerCase() === name.toLowerCase())) {
      toast.error('Modelo repetido', `"${name}" já está na lista.`)
      return
    }
    setRows((prev) => [...prev, { name, displayName: name, isEnabled: true, isDefault: prev.length === 0 }])
    setNewModel('')
  }

  const submit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (blocked) return
    try {
      await save.mutateAsync({ providerId: provider.id, models: toInput(rows) })
      toast.success('Catálogo salvo', `Modelos de "${provider.displayName}" atualizados.`)
      onClose()
    } catch {
      toast.error('Falha ao salvar', 'Verifique os modelos e tente novamente.')
    }
  }

  return (
    <div className="modal-scrim">
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1"><i className="fa-solid fa-sliders"></i> Modelos · {provider.displayName}</h2>
          <PoButton type="button" className="modal-x" onClick={onClose} aria-label="Fechar"><i className="fa-solid fa-xmark"></i></PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">
          {rows.length === 0 && (
            <div className="u-empty-cell">Nenhum modelo. Adicione ao menos um abaixo.</div>
          )}

          {rows.length > 0 && (
            <div className="table-wrap">
              <PoTable className="rt-table">
                <thead>
                  <tr>
                    <th>Modelo</th>
                    <th style={{ width: 90 }}>Habilitado</th>
                    <th style={{ width: 70 }}>Padrão</th>
                    <th style={{ width: 40 }}></th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((r) => (
                    <tr key={r.name}>
                      <td className="mono u-fs-12">{r.name}</td>
                      <td>
                        <PoCheckbox
                          type="checkbox"
                          checked={r.isEnabled}
                          onChange={(e) => setEnabled(r.name, e.target.checked)}
                          aria-label={`Habilitar ${r.name}`}
                        />
                      </td>
                      <td>
                        <PoCheckbox
                          type="radio"
                          name="default-model"
                          checked={r.isDefault && r.isEnabled}
                          disabled={!r.isEnabled}
                          onChange={() => setDefault(r.name)}
                          aria-label={`Definir ${r.name} como padrão`}
                        />
                      </td>
                      <td>
                        <PoActions className="row-actions">
                          <PoButton type="button" className="danger" title="Remover" aria-label={`Remover ${r.name}`} onClick={() => remove(r.name)}>
                            <i className="fa-solid fa-trash"></i>
                          </PoButton>
                        </PoActions>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </PoTable>
            </div>
          )}

          <div className="u-col u-gap-4">
            <label className="form-label">Adicionar modelo</label>
            <div className="u-row u-gap-6">
              <PoInput
                className="form-input mono"
                value={newModel}
                onChange={(e) => setNewModel(e.target.value)}
                onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); add() } }}
                placeholder="claude-opus-4-8"
              />
              <PoButton type="button" className="btn-mini" onClick={add}>
                <i className="fa-solid fa-plus"></i> Adicionar
              </PoButton>
            </div>
            <small className="muted u-fs-12">
              Use exatamente o nome que a ferramenta espera — é ele que vai para a execução e para o cálculo de custo.
            </small>
          </div>

          {blocked && (
            <div className="modal-warn u-row u-items-center u-gap-8">
              <i className="fa-solid fa-triangle-exclamation"></i>
              <span>Marque qual modelo habilitado será o <b>padrão</b> antes de salvar.</span>
            </div>
          )}
        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={save.isPending}>Cancelar</PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={save.isPending || blocked}>
            {save.isPending
              ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
              : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
