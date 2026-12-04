import { PoBreadcrumb, PoButtonGroup, PoButton, PoSelect, PoInput } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// HandoffPage — "Handoff e Tokens": a passagem de bastão entre as etapas das execuções do
// projeto ativo. Cada linha é a entrega de uma etapa do workflow para a seguinte (ou para o
// encerramento), com os tokens e o custo que a produziram, a espera até o próximo agente
// começar e o arquivo pelo qual o handoff vai por referência ao prompt seguinte (RIC-227).
// Tudo sai dos stepRuns gravados na execução (GET /api/handoffs); a tela só lê.
import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { KpiCard, Panel, ProgressItem, StatCard } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { Modal } from '../../components/ui/Modal'
import { Gauge } from '../../components/charts/Charts'
import { useHandoffs } from '../../hooks/useHandoffs'
import { stepCostLabel, stepCostTitle, totalCostLabel, totalCostTitle, unreportedCount } from '../../lib/cost'
import { fmtDateTime, fmtDuration, fmtTokens } from '../Dashboard/format'
import type { HandoffDto, HandoffStatus } from '../../types/api'

const DAY_OPTIONS = [7, 30, 90] as const

const FILTERS = ['Todos', 'Entregues', 'Aguardando', 'Retornos', 'Com falha'] as const
type Filter = (typeof FILTERS)[number]

const ALL_AGENTS = ''

const STATUS_META: Record<HandoffStatus, { label: string; cls: string; icon: string }> = {
  delivered: { label: 'Entregue', cls: 'u-t-done', icon: 'fa-circle-check' },
  waiting: { label: 'Aguardando', cls: 'u-t-retry', icon: 'fa-hourglass-half' },
  closed: { label: 'Encerrou a execução', cls: 'u-t-primary', icon: 'fa-flag-checkered' },
  failed: { label: 'Falhou', cls: 'u-t-failed', icon: 'fa-circle-xmark' },
  interrupted: { label: 'Interrompido', cls: 'u-t-cancel', icon: 'fa-ban' },
}

function matches(h: HandoffDto, filter: Filter) {
  switch (filter) {
    case 'Entregues': return h.status === 'delivered' || h.status === 'closed'
    case 'Aguardando': return h.status === 'waiting'
    case 'Retornos': return h.kind === 'return'
    case 'Com falha': return h.status === 'failed' || h.status === 'interrupted'
    default: return true
  }
}

function issueOf(h: HandoffDto) {
  return h.issueKey || h.executionId.slice(0, 8)
}

function targetLabel(h: HandoffDto) {
  if (h.toAgent) return h.toAgent
  return h.status === 'waiting' ? 'próxima etapa' : 'encerramento'
}

function fmtWait(seconds?: number | null) {
  return seconds == null ? '—' : fmtDuration(seconds * 1000)
}

function StatusLabel({ h }: { h: HandoffDto }) {
  const meta = STATUS_META[h.status] ?? STATUS_META.delivered
  return (
    <span className={`u-fs-12 ${meta.cls}`}>
      <i className={`fa-solid ${meta.icon}`}></i> {meta.label}
    </span>
  )
}

/** Retorno de loop e gate humano marcados ao lado do par de agentes. */
function HandoffFlags({ h }: { h: HandoffDto }) {
  return (
    <>
      {h.kind === 'return' && (
        <span className="chip soft" title="A etapa seguinte é anterior: retorno de um loop de qualidade">
          <i className="fa-solid fa-rotate-left"></i> retorno
        </span>
      )}
      {h.requiresApproval && (
        <span className="chip soft" title="A etapa de origem tem gate de aprovação humana antes do handoff">
          <i className="fa-solid fa-user-check"></i> gate
        </span>
      )}
      {h.runs > 1 && (
        <span className="chip soft" title={`Mesa redonda: ${h.agents.join(', ')}`}>
          <i className="fa-solid fa-users"></i> {h.runs} turnos
        </span>
      )}
    </>
  )
}

export function HandoffPage() {
  const [days, setDays] = useState<number>(30)
  const [filter, setFilter] = useState<Filter>('Todos')
  const [agent, setAgent] = useState(ALL_AGENTS)
  const [search, setSearch] = useState('')
  const [viewingId, setViewingId] = useState<string | null>(null)
  const { data, isLoading, isFetching, isError } = useHandoffs(days)

  const all = useMemo(() => data?.items ?? [], [data])
  const viewing = viewingId ? all.find((h) => h.id === viewingId) ?? null : null

  const agents = useMemo(
    () => [...new Set(all.map((h) => h.fromAgent))].sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [all],
  )
  const activeAgent = agent === ALL_AGENTS || agents.includes(agent) ? agent : ALL_AGENTS

  const rows = useMemo(() => {
    const q = search.trim().toLowerCase()
    return all
      .filter((h) => matches(h, filter))
      .filter((h) => activeAgent === ALL_AGENTS || h.fromAgent === activeAgent)
      .filter((h) =>
        !q ||
        (h.issueKey ?? '').toLowerCase().includes(q) ||
        (h.issueTitle ?? '').toLowerCase().includes(q) ||
        h.fromAgent.toLowerCase().includes(q) ||
        (h.toAgent ?? '').toLowerCase().includes(q) ||
        (h.workflowName ?? '').toLowerCase().includes(q))
  }, [all, filter, activeAgent, search])

  // KPIs do período inteiro: os filtros mexem na tabela, não no retrato da janela.
  const totals = useMemo(() => {
    const tokens = all.reduce((n, h) => n + h.tokens, 0)
    const cost = all.reduce((n, h) => n + h.costUsd, 0)
    const waits = all.filter((h) => h.waitSeconds != null).map((h) => h.waitSeconds!)
    const delivered = all.filter((h) => h.status === 'delivered' || h.status === 'closed').length
    const waiting = all.filter((h) => h.status === 'waiting').length
    return {
      total: all.length,
      tokens,
      cost,
      avgTokens: all.length > 0 ? Math.round(tokens / all.length) : 0,
      avgWait: waits.length > 0 ? waits.reduce((a, b) => a + b, 0) / waits.length : null,
      maxWait: waits.length > 0 ? Math.max(...waits) : null,
      returns: all.filter((h) => h.kind === 'return').length,
      gates: all.filter((h) => h.requiresApproval).length,
      delivered,
      waiting,
      broken: all.length - delivered - waiting,
      deliveredPct: all.length > 0 ? Math.round((100 * delivered) / all.length) : 0,
    }
  }, [all])

  // Quem mais consome para entregar: tokens por agente de origem, na tabela filtrada.
  const byAgent = useMemo(() => {
    const map = new Map<string, { agent: string; handoffs: number; tokens: number; cost: number }>()
    for (const h of rows) {
      const cur = map.get(h.fromAgent) ?? { agent: h.fromAgent, handoffs: 0, tokens: 0, cost: 0 }
      cur.handoffs += 1
      cur.tokens += h.tokens
      cur.cost += h.costUsd
      map.set(h.fromAgent, cur)
    }
    return [...map.values()].sort((a, b) => b.tokens - a.tokens).slice(0, 8)
  }, [rows])
  const maxAgentTokens = byAgent[0]?.tokens ?? 0

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Utilitários</li>
          <li>Handoff e Tokens</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Handoff e Tokens</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            <PoButtonGroup className="u-row u-gap-6 u-wrap" role="group" aria-label="Filtrar por situação">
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
            <PoButtonGroup className="u-row u-gap-6" role="group" aria-label="Período">
              {DAY_OPTIONS.map((d) => (
                <PoButton
                  key={d}
                  type="button"
                  className={`chip${days === d ? ' chip-on' : ''}`}
                  onClick={() => setDays(d)}
                >
                  {days === d && <i className="fa-solid fa-check"></i>} {d}d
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
        <KpiCard icon="fa-right-left" className="brand kpi-hero">
          <div className="stat-kicker">Handoffs · {days}d</div>
          <div className="stat-value u-fs-40">{totals.total}</div>
          <div className="stat-delta">
            {data?.executions ?? 0} {(data?.executions ?? 0) === 1 ? 'execução' : 'execuções'} · {totals.gates} com gate
          </div>
        </KpiCard>

        <StatCard kicker="Tokens" value={fmtTokens(totals.tokens)} sub={`média de ${fmtTokens(totals.avgTokens)} por entrega`} icon="fa-coins" iconColor="var(--tt-primary)" />

        <StatCard
          kicker="Custo"
          value={<span title={totalCostTitle(all)}>{totalCostLabel(totals.cost, all)}</span>}
          sub={unreportedCount(all) > 0 ? `${unreportedCount(all)} sem custo reportado` : 'reportado pelas ferramentas'}
          icon="fa-dollar-sign"
          iconColor="var(--wf-middle)"
        />

        <StatCard
          kicker="Espera média"
          value={totals.avgWait == null ? '—' : fmtWait(Math.round(totals.avgWait))}
          sub={totals.maxWait == null ? 'entre entrega e recebimento' : `maior espera: ${fmtWait(totals.maxWait)}`}
          icon="fa-hourglass-half"
          iconColor="var(--st-retry)"
        />

        <StatCard kicker="Retornos" value={String(totals.returns)} sub="voltas por loop de qualidade" icon="fa-rotate-left" iconColor="var(--st-failed)" />

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Entregas concluídas · {days}d</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={totals.deliveredPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{totals.deliveredPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{totals.delivered}</b>
                <small>entregues</small>
              </div>
              <div>
                <b className="u-t-retry">{totals.waiting}</b>
                <small>aguardando</small>
              </div>
              <div>
                <b className="u-t-failed">{totals.broken}</b>
                <small>com falha</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </div>

      <Panel
        title="Por handoff"
        sub={`· últimos ${days} dias · ${rows.length} ${rows.length === 1 ? 'entrega' : 'entregas'}`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={activeAgent} onChange={(e) => setAgent(e.target.value)} aria-label="Agente de origem">
              <option value={ALL_AGENTS}>Todos os agentes</option>
              {agents.map((a) => <option key={a} value={a}>{a}</option>)}
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Buscar ISSUE, agente ou workflow…" />
            </div>
          </div>
        }
      >
        {isLoading && <TableSkeleton rows={6} cols={['text', 'text', 'chip', 'right', 'right', 'right', 'short', 'actions']} />}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar os handoffs. A API está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Atividade</th>
                  <th>De → para</th>
                  <th>Situação</th>
                  <th className="ta-r">Tokens</th>
                  <th className="ta-r">Custo</th>
                  <th className="ta-r" title="Do fim da entrega ao início da etapa seguinte">Espera</th>
                  <th>Entregue em</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((h) => (
                  <tr key={h.id} className={h.status === 'failed' || h.status === 'interrupted' ? 'row-warn' : undefined}>
                    <td>
                      <b>{issueOf(h)}</b>
                      {h.issueTitle && <div className="muted u-fs-12">{h.issueTitle}</div>}
                      {h.workflowName && <div className="mono u-fs-12 muted">{h.workflowName}</div>}
                    </td>
                    <td>
                      <div className="u-row u-items-center u-gap-6 u-wrap">
                        <b>{h.fromAgent}</b>
                        <i className={`fa-solid ${h.kind === 'return' ? 'fa-arrow-turn-up' : 'fa-arrow-right'} muted`}></i>
                        <span className={h.toAgent ? undefined : 'muted u-italic'}>{targetLabel(h)}</span>
                      </div>
                      <div className="u-row u-gap-6 u-wrap u-items-center">
                        <span className="muted u-fs-12">
                          etapa {h.fromStepOrder}{h.toStepOrder != null ? ` → ${h.toStepOrder}` : ''}
                        </span>
                        <HandoffFlags h={h} />
                      </div>
                    </td>
                    <td><StatusLabel h={h} /></td>
                    <td className="ta-r mono" title={`${h.tokens.toLocaleString('pt-BR')} tokens`}>{fmtTokens(h.tokens)}</td>
                    <td className="ta-r mono" title={stepCostTitle(h)}>{stepCostLabel(h)}</td>
                    <td className="ta-r muted">{fmtWait(h.waitSeconds)}</td>
                    <td className="muted u-fs-12">{fmtDateTime(h.handedOffAt)}</td>
                    <td className="ta-r">
                      <PoActions className="row-actions">
                        <PoButton
                          title="Visualizar"
                          aria-label={`Visualizar o handoff de ${h.fromAgent} em ${issueOf(h)}`}
                          onClick={() => setViewingId(h.id)}
                        >
                          <i className="fa-solid fa-eye"></i>
                        </PoButton>
                      </PoActions>
                    </td>
                  </tr>
                ))}
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={8}>
                      <div className="empty-state">
                        <i className="fa-solid fa-right-left"></i>{' '}
                        {all.length === 0
                          ? `Nenhum handoff nos últimos ${days} dias.`
                          : 'Nenhum handoff encontrado com estes filtros.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Cada linha é a entrega de uma etapa do workflow para a seguinte,
          montada das etapas gravadas na execução. Tokens e custo são os da etapa de origem; turnos de mesa redonda
          contam como uma entrega só. Quando o passo declara artefato, o handoff vai por referência: o próximo agente
          recebe o caminho do arquivo e um trecho, não o texto inteiro.
        </div>
      </Panel>

      {byAgent.length > 0 && (
        <div className="u-mt-12">
          <Panel title="Tokens por agente" sub="· quem mais consome para entregar, nos handoffs filtrados">
            {byAgent.map((a) => (
              <ProgressItem
                key={a.agent}
                label={a.agent}
                sub={`· ${a.handoffs} ${a.handoffs === 1 ? 'entrega' : 'entregas'} · $${a.cost.toFixed(4)}`}
                value={fmtTokens(a.tokens)}
                pct={maxAgentTokens > 0 ? Math.round((100 * a.tokens) / maxAgentTokens) : 0}
                color="var(--tt-primary)"
              />
            ))}
          </Panel>
        </div>
      )}

      {viewing && <HandoffDetailModal handoff={viewing} onClose={() => setViewingId(null)} />}
    </div>
  )
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="u-col u-gap-4">
      <div className="muted u-fs-12">{label}</div>
      <div>{children}</div>
    </div>
  )
}

function HandoffDetailModal({ handoff: h, onClose }: { handoff: HandoffDto; onClose: () => void }) {
  const navigate = useNavigate()

  return (
    <Modal
      title={<>{h.fromAgent} → {targetLabel(h)}</>}
      icon="fa-right-left"
      width="w-620"
      onClose={onClose}
      closeOnScrim
      footer={
        <>
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>Fechar</PoButton>
          <PoButton type="button" className="btn-mini brand" onClick={() => navigate(`/executions/${h.executionId}`)}>
            <i className="fa-solid fa-diagram-project"></i> Abrir execução
          </PoButton>
        </>
      }
    >
      <div className="u-row u-gap-8 u-wrap u-items-center">
        <StatusLabel h={h} />
        <HandoffFlags h={h} />
        {h.executionMode && <span className="model-chip">{h.executionMode}</span>}
      </div>

      <div>
        <label className="form-label">Atividade</label>
        <div><b>{issueOf(h)}</b>{h.issueTitle && <> · {h.issueTitle}</>}</div>
        <div className="muted u-fs-12">
          {h.workflowName ? <span className="mono">{h.workflowName}</span> : 'workflow não informado'} · execução {h.executionStatus}
        </div>
      </div>

      <div>
        <label className="form-label">Passagem</label>
        <div className="u-row u-gap-14 u-wrap">
          <Field label={`Etapa ${h.fromStepOrder} · origem`}><b>{h.fromAgent}</b></Field>
          <Field label={h.toStepOrder != null ? `Etapa ${h.toStepOrder} · destino` : 'Destino'}>
            {h.toAgent ? <b>{h.toAgent}</b> : <span className="muted u-italic">{targetLabel(h)}</span>}
          </Field>
          {h.agents.length > 1 && <Field label="Participantes">{h.agents.join(', ')}</Field>}
        </div>
      </div>

      <div>
        <label className="form-label">Tempo</label>
        <div className="u-row u-gap-14 u-wrap">
          <Field label="Início da etapa">{fmtDateTime(h.startedAt)}</Field>
          <Field label="Entrega">{fmtDateTime(h.handedOffAt)}</Field>
          <Field label="Recebido">{h.receivedAt ? fmtDateTime(h.receivedAt) : '—'}</Field>
          <Field label="Duração">{h.durationSeconds != null ? fmtWait(h.durationSeconds) : '—'}</Field>
          <Field label="Espera">{fmtWait(h.waitSeconds)}</Field>
        </div>
      </div>

      <div>
        <label className="form-label">Consumo da etapa de origem</label>
        <div className="u-row u-gap-14 u-wrap">
          <Field label="Tokens"><b>{h.tokens.toLocaleString('pt-BR')}</b></Field>
          <Field label="Custo"><span title={stepCostTitle(h)}>{stepCostLabel(h)}</span></Field>
          <Field label="Voltas do modelo">{h.turns ?? '—'}</Field>
          <Field label="Registros">{h.runs}</Field>
          <Field label="Retentativas">{h.retries}</Field>
        </div>
      </div>

      <div>
        <label className="form-label">Entrega</label>
        {h.artifactPath
          ? <div className="mono u-fs-12" title="Arquivo pelo qual o handoff vai por referência">{h.artifactPath}</div>
          : <p className="muted u-italic" style={{ margin: 0 }}>O passo não declara artefato: a saída segue inteira no prompt seguinte.</p>}
        {h.outputSummary
          ? <p style={{ margin: '8px 0 0', whiteSpace: 'pre-wrap' }}>{h.outputSummary}</p>
          : <p className="muted u-italic" style={{ margin: '8px 0 0' }}>Sem resumo registrado.</p>}
      </div>
    </Modal>
  )
}
