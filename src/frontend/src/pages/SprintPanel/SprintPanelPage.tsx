import { PoButton, PoSelect, PoInput, PoButtonGroup } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
// SprintPanelPage.tsx — Painel Jira (RIC-255). Instrumento de acompanhamento
// diario: le a sprint ao vivo do Jira e nao recalcula nada no cliente.
import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { api, apiErrorMessage } from '../../lib/api'
import { useMyProjects } from '../../hooks/useActivities'
import { Panel, KpiCard as IndicatorCard } from '../../components/widgets/Widgets'
import { SprintGauge } from './SprintGauge'
import type {
  SprintPanel, SprintPanelSprintOption, SprintPanelBucket, SprintPanelIssueHistory,
} from '../../types/api'
import '../../styles/sprint-panel.css'

type Scope = 'team' | 'mine'
type Filter = { team: string; sprint: string | null; startDate: string; endDate: string; scope: Scope }
type SprintPanelTeam = { key: string; name: string }

const BUCKET_COLOR: Record<SprintPanelBucket, string> = {
  todo: 'var(--fg3)',
  development: 'var(--aqua)',
  codeReview: 'var(--indigo)',
  testing: 'var(--orange)',
  done: 'var(--green)',
  unmapped: 'var(--fg3)',
}

const NESTED: SprintPanelBucket[] = ['development', 'codeReview', 'testing']

function fmtPercent(value: number): string {
  return value.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
}

export function SprintPanelPage() {
  const navigate = useNavigate()
  const { data: projects } = useMyProjects()
  const projectId = projects?.[0]?.projectId ?? ''

  const [pageState, setPageState] = useState({ key: "", page: 1 })
  const [issueStatus, setIssueStatus] = useState('')
  const pageSize = 10
  const [filter, setFilter] = useState<Filter>({
    team: '', sprint: null, startDate: '', endDate: '', scope: 'team',
  })

  const { data: teams } = useQuery({
    queryKey: ['sprint-panel', 'teams', projectId],
    enabled: !!projectId,
    queryFn: async () => {
      const { data } = await api.get<SprintPanelTeam[]>('/api/sprint-panel/teams', { params: { projectId } })
      return data
    },
  })
  // Sem escolha, vale o primeiro time configurado, o mesmo que o servidor assume.
  const team = filter.team || teams?.[0]?.key || ''

  const { data: sprints } = useQuery({
    queryKey: ['sprint-panel', 'sprints', projectId, team],
    enabled: !!projectId && !!team,
    queryFn: async () => {
      const { data } = await api.get<SprintPanelSprintOption[]>(
        '/api/sprint-panel/sprints', { params: { projectId, team } })
      return data
    },
  })

  const useRange = !!filter.startDate && !!filter.endDate
  const { data, isLoading, isError, error, refetch, isFetching } = useQuery({
    queryKey: ['sprint-panel', projectId, filter, team],
    enabled: !!projectId && !!team,
    // Leitura ao vivo custa 2-5s no Jira; um minuto de cache evita repetir a
    // consulta a cada troca de aba sem escurecer o dado do dia.
    staleTime: 60_000,
    retry: false,
    queryFn: async () => {
      const { data } = await api.get<SprintPanel>('/api/sprint-panel', {
        params: {
          projectId,
          sprint: useRange ? undefined : filter.sprint ?? undefined,
          startDate: useRange ? filter.startDate : undefined,
          endDate: useRange ? filter.endDate : undefined,
          onlyMine: filter.scope === 'mine',
          team,
        },
      })
      return data
    },
  })

  // O desenvolvedor vem do campo "Desenvolvedor" da issue ja no carregamento. Quando ele esta
  // vazio, o changelog do Jira completa (quem concluiu o desenvolvimento, sub-tarefa de
  // codificacao ou responsavel anterior) — leitura cara, por isso entra por acao do usuario.
  const [history, setHistory] = useState<Record<string, SprintPanelIssueHistory> | null>(null)
  const [loadingHistory, setLoadingHistory] = useState(false)

  async function loadHistory() {
    if (!projectId || !data?.issues.length) return
    setLoadingHistory(true)
    try {
      const { data: map } = await api.get<Record<string, SprintPanelIssueHistory>>(
        '/api/sprint-panel/issue-history',
        {
          params: {
            projectId,
            keys: data.issues.map((i) => i.key).join(','),
          },
        },
      )
      setHistory(map)
    } finally {
      setLoadingHistory(false)
    }
  }

  const statusOptions = [...new Set(data?.issues.map(i => i.status) ?? [])].sort((a, b) => a.localeCompare(b, 'pt-BR'))
  const filteredIssues = (data?.issues ?? []).filter(i => !issueStatus || i.status === issueStatus)
  const pageKey = JSON.stringify([projectId, filter, issueStatus])
  const totalPages = Math.max(1, Math.ceil(filteredIssues.length / pageSize))
  const page = Math.min(pageState.key === pageKey ? pageState.page : 1, totalPages)
  const visibleIssues = filteredIssues.slice((page - 1) * pageSize, page * pageSize)
  const changePage = (next: number) => setPageState({ key: pageKey, page: next })

  const status = (error as { response?: { status?: number } } | undefined)?.response?.status
  if (isError && status === 424) {
    return (
      <div className="sp-page">
        <Panel title="Painel Jira">
          <div className="sp-empty">
            <b>Verifique sua conexão com o Jira.</b>
            <p>{apiErrorMessage(error, 'Confira o host e o token do Jira na configuração pessoal.')}</p>
            <PoButton className="sp-btn" type="button" onClick={() => navigate('/settings/personal')}>
              Configuração pessoal
            </PoButton>
          </div>
        </Panel>
      </div>
    )
  }

  const byBucket = new Map(data?.buckets.map((b) => [b.bucket, b]) ?? [])
  const committed = data?.committed.issueCount ?? 0
  const pctOf = (n: number) => (committed > 0 ? (n * 100) / committed : 0)

  return (
    <div className="sp-page">
      <div className="sp-head">
        <div>
          <div className="sp-crumb">Painel · Jira</div>
          <h1 className="sp-title">
            {useRange ? 'Período selecionado' : data?.period.sprintName ?? 'Sprint atual'}
            {data?.period.startDate && (
              <small>
                {data.period.startDate.split('-').reverse().join('/')} a{' '}
                {data.period.endDate?.split('-').reverse().join('/')}
              </small>
            )}
          </h1>
        </div>
        <div className="sp-stamp">
          {isFetching ? 'Atualizando…' : data && `Atualizado ${new Date(data.fetchedAt).toLocaleTimeString('pt-BR')}`}
        </div>
      </div>

      <div className="panel">
        <div className="sp-filterbar">
          <div className="sp-fb-group">
            <span className="sp-fb-lbl">Time</span>
            <PoSelect
              className="sp-sel"
              aria-label="Time"
              disabled={filter.scope === 'mine'}
              value={team}
              onChange={(e) => setFilter((f) => ({ ...f, team: e.target.value, sprint: null }))}
            >
              {teams?.map((t) => (
                <option key={t.key} value={t.key}>{t.name}</option>
              ))}
            </PoSelect>
          </div>

          <div className="sp-fb-sep"></div>

          <div className="sp-fb-group">
            <span className="sp-fb-lbl">Sprint</span>
            <PoSelect
              className="sp-sel"
              aria-label="Sprint"
              disabled={useRange}
              value={filter.sprint ?? ''}
              onChange={(e) => setFilter((f) => ({ ...f, sprint: e.target.value || null }))}
            >
              <option value="">Sprint atual</option>
              {sprints?.map((s) => (
                <option key={s.name} value={s.name}>{s.name}</option>
              ))}
            </PoSelect>
          </div>

          <div className="sp-fb-sep"></div>

          <div className="sp-fb-group">
            <span className="sp-fb-lbl">Ou período</span>
            <PoInput
              className="sp-date" type="date" aria-label="Data inicial" value={filter.startDate}
              onChange={(e) => setFilter((f) => ({ ...f, startDate: e.target.value }))}
            />
            <span className="sp-fb-to">até</span>
            <PoInput
              className="sp-date" type="date" aria-label="Data final" value={filter.endDate}
              onChange={(e) => setFilter((f) => ({ ...f, endDate: e.target.value }))}
            />
          </div>

          <div className="sp-fb-sep"></div>

          <PoButtonGroup className="sp-seg" role="group" aria-label="Escopo">
            {(['team', 'mine'] as Scope[]).map((s) => (
              <PoButton
                key={s}
                type="button"
                className={`sp-seg-btn${filter.scope === s ? ' on' : ''}`}
                aria-pressed={filter.scope === s}
                onClick={() => setFilter((f) => ({ ...f, scope: s }))}
              >
                {s === 'team' ? 'Time' : 'Eu'}
              </PoButton>
            ))}
          </PoButtonGroup>

          <div className="sp-spacer"></div>

          <PoButton
            className="sp-btn ghost" type="button"
            onClick={() => setFilter({ team: '', sprint: null, startDate: '', endDate: '', scope: 'team' })}
          >
            Limpar
          </PoButton>
          <PoButton className="sp-btn" type="button" onClick={() => refetch()}>Atualizar</PoButton>
        </div>
      </div>

      {isLoading && <div className="sp-loading">Consultando o Jira…</div>}

      {filter.scope === 'mine' && (
        <p className="sp-muted">Desenvolvimento concluído por você: codificação encerrada nas Stories,
          conclusão na própria Manutenção, Apoio e Spike encerrados por você e horas ou conclusão próprias no Dataload associado. Todos os projetos acessíveis,
          {useRange ? ' pela data da conclusão no período selecionado.' : ' nas sprints selecionadas.'}
          {' '}Os indicadores contam sua conclusão do desenvolvimento; a tabela mantém o status atual no Jira.</p>
      )}

      {isError && status !== 401 && (
        <div className="sp-alert sp-alert-error">
          <span className="sp-alert-ic">!</span>
          <div>{apiErrorMessage(error, 'Não foi possível ler a sprint no Jira.')}</div>
        </div>
      )}

      {data && (
        <>
          <div className="sp-kpi-row">
            <KpiCard
              kicker="A fazer" icon="fa-list-check" rail={BUCKET_COLOR.todo}
              count={byBucket.get('todo')?.tally.issueCount ?? 0}
            />
            <KpiCard
              kicker="Em andamento" icon="fa-gears" rail={BUCKET_COLOR.development}
              count={data.inProgress.issueCount}
              sub={NESTED
                .map((b) => `${byBucket.get(b)?.tally.issueCount ?? 0} ${byBucket.get(b)?.label.toLowerCase()}`)
                .join(' · ')}
            />
            <KpiCard
              kicker="Concluído" icon="fa-circle-check" rail={BUCKET_COLOR.done}
              count={byBucket.get('done')?.tally.issueCount ?? 0}
              sub={`${fmtPercent(data.pace.completedPercent)}% das issues comprometidas`}
            />
            <KpiCard
              kicker="Retrabalho" icon="fa-rotate-left" rail="var(--red)"
              count={data.reworkTally.issueCount}
              sub={filter.scope === 'mine' ? 'Bugs registrados pelo QA em entregas suas' : `${data.rework.filter((r) => r.originKey).length} com origem vinculada`}
            />
            <IndicatorCard icon="fa-flag-checkered" className="sp-stat brand">
              <div className="sp-stat-kicker">{useRange ? 'Issues no período' : 'Comprometido na sprint'}</div>
              <div className="sp-stat-value">
                {committed} <span className="sp-stat-unit">issues</span>
              </div>

            </IndicatorCard>
          </div>

          <div className="sp-main-grid">
            <Panel
              title="Distribuição do fluxo"
              sub="status reais do board"
              actions={<span className="sp-pill">{committed} issues</span>}
            >
              <div className="sp-flow">
                <FlowRow
                  label="A fazer" color={BUCKET_COLOR.todo}
                  count={byBucket.get('todo')?.tally.issueCount ?? 0}
                  pct={pctOf(byBucket.get('todo')?.tally.issueCount ?? 0)}
                />
                <FlowRow
                  label="Em andamento" color="var(--blue)"
                  count={data.inProgress.issueCount}
                  pct={pctOf(data.inProgress.issueCount)}
                />
                <div className="sp-flow-nest">
                  {NESTED.map((b) => {
                    const bucket = byBucket.get(b)
                    return (
                      <FlowRow
                        key={b}
                        label={bucket?.label ?? b} color={BUCKET_COLOR[b]}
                        count={bucket?.tally.issueCount ?? 0}
                        pct={pctOf(bucket?.tally.issueCount ?? 0)}
                        sub={bucket?.statuses.join(', ')}
                      />
                    )
                  })}
                </div>
                <FlowRow
                  label="Concluído" color={BUCKET_COLOR.done}
                  count={byBucket.get('done')?.tally.issueCount ?? 0}
                  pct={pctOf(byBucket.get('done')?.tally.issueCount ?? 0)}
                />
              </div>
            </Panel>

            <Panel title={useRange ? 'Ritmo do período' : 'Ritmo da sprint'} sub="entregue vs decorrido">
              <SprintGauge
                completedPercent={data.pace.completedPercent}
                elapsedPercent={data.pace.elapsedPercent}
                health={data.pace.health}
                doneCount={byBucket.get('done')?.tally.issueCount ?? 0}
                totalCount={committed}
              />
            </Panel>
          </div>

          <Panel
            title={useRange ? 'Issues do período' : 'Issues da sprint'}
            sub="conclusões mais recentes primeiro"
            foot={data.issues.length > 0 && <div className="crud-pager">
              <span className="muted u-fs-12">Página {page} de {totalPages} · {filteredIssues.length} issues</span>
              <div className="pager-ctrls u-row u-gap-6">
                <PoButton type="button" className="btn-mini ghost xs" disabled={page <= 1} onClick={() => changePage(page - 1)}>Anterior</PoButton>
                <PoButton type="button" className="btn-mini ghost xs" disabled={page >= totalPages} onClick={() => changePage(page + 1)}>Próxima</PoButton>
              </div>
            </div>}
            actions={
              <div className="sp-acts">
                <PoSelect className="sp-sel" aria-label="Status das issues" value={issueStatus} onChange={e => setIssueStatus(e.target.value)}>
                  <option value="">Todos os status</option>
                  {statusOptions.map(value => <option key={value} value={value}>{value}</option>)}
                </PoSelect>
                <span className="sp-pill">
                  {filteredIssues.length} issues
                </span>
                <PoButton
                  className="sp-btn"
                  type="button"
                  disabled={loadingHistory || data.issues.length === 0}
                  onClick={loadHistory}
                >
                  {loadingHistory ? 'Carregando…' : 'Carregar histórico'}
                </PoButton>
              </div>
            }
          >
            {filteredIssues.length === 0 ? (
              <div className="sp-empty-inline">Nenhuma issue no filtro selecionado.</div>
            ) : (
              <div className="sp-tbl-scroll">
                <PoTable className="sp-tbl">
                  <thead>
                    <tr>
                      <th>Issue</th><th>Nome</th><th>Status</th><th>Escopo</th>
                      {filter.scope === 'mine' && <th>Conclusão do desenvolvimento</th>}
                      <th>Desenvolvedor</th><th>Responsável atual</th>
                    </tr>
                  </thead>
                  <tbody>
                    {visibleIssues.map((i) => (
                      <tr key={i.key} className={i.bucket === 'excluded' ? 'sp-row-out' : undefined}>
                        <td>
                          {i.url ? (
                            <a
                              className="sp-key sp-link"
                              href={i.url}
                              target="_blank"
                              rel="noreferrer"
                            >
                              {i.key}
                            </a>
                          ) : (
                            <span className="sp-key">{i.key}</span>
                          )}
                        </td>
                        <td className="sp-sum">{i.summary}</td>
                        <td>
                          {i.status}
                          {i.bucket === 'excluded' && (
                            <span className="sp-pill sp-pill-out sp-t-warn">fora do total</span>
                          )}
                        </td>
                        <td>
                          {i.addedAfterSprintStart === true ? (
                            <span className="sp-pill sp-pill-red">Não planejada</span>
                          ) : i.addedAfterSprintStart === false ? (
                            <span className="sp-pill">Planejada</span>
                          ) : (
                            <span className="sp-pending">—</span>
                          )}
                        </td>
                        {filter.scope === 'mine' && (
                          <td>
                            {i.developmentEvidence ? <>
                              <div>{i.developmentEvidence.completedAt.slice(0, 10).split('-').reverse().join('/')}</div>
                              <div className="sp-muted">{i.developmentEvidence.reason}</div>
                              {i.url && <a className="sp-link" href={`${i.url.slice(0, i.url.lastIndexOf('/') + 1)}${i.developmentEvidence.sourceKey}`} target="_blank" rel="noreferrer">{i.developmentEvidence.sourceKey}</a>}
                            </> : '—'}
                          </td>
                        )}
                        <td className={i.developerName || history ? undefined : 'sp-pending'}>
                          {i.developerName || history?.[i.key]?.previousAssignee || '—'}
                        </td>
                        <td>{i.assigneeName ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </PoTable>
              </div>
            )}
          </Panel>
        </>
      )}
    </div>
  )
}

function KpiCard({ kicker, icon, rail, count, sub }: {
  kicker: string; icon: string; rail: string; count: number; sub?: string
}) {
  return (
    <IndicatorCard icon={icon} iconColor={rail} className="sp-stat">
      <div className="sp-stat-kicker">{kicker}</div>
      <div className="sp-stat-value">
        {count}
      </div>
      {sub && <div className="sp-stat-sub">{sub}</div>}
    </IndicatorCard>
  )
}

function FlowRow({ label, color, count, pct, sub }: {
  label: string; color: string; count: number; pct: number; sub?: string
}) {
  return (
    <div className="sp-flow-item">
      <div className="sp-flow-top">
        <span className="sp-flow-dot" style={{ background: color }}></span>
        <span className="sp-flow-name">
          {label}
          {sub && <span className="sp-flow-sub">{sub}</span>}
        </span>
        <span className="sp-flow-num">
          <b>{count}</b> {count === 1 ? 'issue' : 'issues'}
        </span>
      </div>
      <div className="sp-flow-track">
        <span style={{ width: `${Math.min(100, pct)}%`, background: color }}></span>
      </div>
    </div>
  )
}
