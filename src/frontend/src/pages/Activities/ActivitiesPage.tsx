import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoBadge } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useEffect, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { useActivities, useActivitiesSummary, useCancelActivityExecution } from '../../hooks/useActivities'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { apiErrorMessage } from '../../lib/api'
import { useCatalogSyncStatus } from '../../hooks/useCatalogSync'
import { useAuth } from '../../lib/auth'
import { CreateActivityModal } from './CreateActivityModal'
import { SyncPendingModal } from './SyncPendingModal'
import { LaunchCliModal } from './LaunchCliModal'
import { KpiCard, Panel, WorkflowBadge } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import type { ActivityDto } from '../../types/api'
import { TokensValue } from '../../components/widgets/TokensValue'
import { activityTokens } from '../../lib/tokens'
import { isActivityFinished } from '../../lib/activityExecution'

// Deriva a situação da atividade a partir do último estado de execução
function activityStatus(a: ActivityDto): string {
  if (!a.isActive) return 'Inativa'
  const s = a.lastExecutionStatus
  if (!s) return 'Pendente'
  if (s === 'Pending') return 'Pendente'
  if (s === 'Running') return 'Em andamento'
  if (s === 'Completed') return 'Concluída'
  if (s === 'Failed') return 'Com falha'
  if (s === 'Cancelled') return 'Cancelada'
  if (s === 'AwaitingApproval') return 'Aguardando aprovação'
  if (s === 'Rejected') return 'Rejeitada'
  return 'Pendente'
}

/** Execucao ainda em aberto: so ela pode ser cancelada. */
const CANCELLABLE = new Set(['Pending', 'Running', 'AwaitingApproval', 'Paused'])

const STATUS_META: Record<string, { color: string; icon: string }> = {
  'Pendente':              { color: 'var(--fg3)',         icon: 'fa-clock' },
  'Em andamento':          { color: 'var(--tt-primary)',  icon: 'fa-circle-notch fa-spin' },
  'Concluída':             { color: 'var(--st-done)',     icon: 'fa-circle-check' },
  'Com falha':             { color: 'var(--st-failed)',   icon: 'fa-circle-xmark' },
  'Cancelada':             { color: 'var(--fg3)',         icon: 'fa-ban' },
  'Aguardando aprovação':  { color: 'var(--st-retry)',    icon: 'fa-hourglass-half' },
  'Rejeitada':             { color: 'var(--st-failed)',   icon: 'fa-thumbs-down' },
  'Inativa':               { color: 'var(--fg3)',         icon: 'fa-toggle-off' },
}

function fmtDate(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

const STATUS_FILTER_OPTS = [
  { label: 'Todas as situações', value: '' },
  { label: 'Em andamento', value: 'Running' },
  { label: 'Concluídas', value: 'Completed' },
  { label: 'Com falha', value: 'Failed' },
  { label: 'Aguardando aprovação', value: 'AwaitingApproval' },
]

/** Rota de retorno da tela de Sincronização: reabre a criação de atividade. */
const CREATE_RETURN_URL = '/activities?new=1'

export function ActivitiesPage() {
  const navigate = useNavigate()
  const confirm = useConfirm()
  const toast = useToast()
  const cancelExecution = useCancelActivityExecution()
  const { isGlobalAdmin } = useAuth()
  const [searchParams, setSearchParams] = useSearchParams()
  const search = searchParams.get('q') ?? ''
  const setSearch = (value: string) => setSearchParams(previous => { const next = new URLSearchParams(previous); if (value) next.set('q', value); else next.delete('q'); return next }, { replace: true })
  const [statusFilter, setStatusFilter] = useState('')
  const [page, setPage] = useState(1)
  // Volta da tela de Sincronização (?new=1): a criação já nasce aberta, retomando
  // exatamente o que o usuário estava fazendo antes do desvio.
  const [showCreate, setShowCreate] = useState(() => searchParams.get('new') === '1')
  const [syncPending, setSyncPending] = useState(false)
  const [checkingSync, setCheckingSync] = useState(false)
  const [launchTarget, setLaunchTarget] = useState<ActivityDto | null>(null)
  const PAGE_SIZE = 10

  const catalogSync = useCatalogSyncStatus()
  const driftFamilies = (catalogSync.data?.families ?? []).filter((f) => f.driftCount > 0)

  // Limpa o marcador da URL para que um F5 não reabra a criação sem o usuário pedir.
  useEffect(() => {
    if (searchParams.get('new') !== '1') return
    const next = new URLSearchParams(searchParams)
    next.delete('new')
    setSearchParams(next, { replace: true })
  }, [searchParams, setSearchParams])

  /**
   * O status é cacheado (o scan real roda no sync do ambiente), então revalida
   * antes de decidir — um número velho aqui manda o usuário sincronizar à toa,
   * ou pior, deixa passar drift que apareceu durante a sessão.
   */
  const startCreate = async () => {
    setCheckingSync(true)
    try {
      const fresh = await catalogSync.refetch()
      const drift = (fresh.data?.families ?? []).reduce((sum, f) => sum + f.driftCount, 0)
      if (drift > 0) setSyncPending(true)
      else setShowCreate(true)
    } finally {
      setCheckingSync(false)
    }
  }

  const { data, isFetching, isLoading } = useActivities({
    status: statusFilter || undefined,
    search: search || undefined,
    page,
    pageSize: PAGE_SIZE,
  })

  // KPIs contados no backend sobre TODO o conjunto (todas as páginas) que casa
  // com a busca — não derivados da página corrente, que contaria só a amostra.
  const { data: summary } = useActivitiesSummary(search || undefined)

  const totalPages = data?.totalPages ?? 1

  const allItems = data?.items ?? []
  const kpis = {
    pendente:     summary?.pending ?? 0,
    emAndamento:  summary?.running ?? 0,
    concluida:    summary?.completed ?? 0,
    comFalha:     summary?.failed ?? 0,
  }

  const handleCancel = async (a: ActivityDto) => {
    if (!a.lastExecutionId) return
    const ok = await confirm({
      title: 'Cancelar atividade?',
      message: <>A execução em aberto de <b>{a.code}</b> será cancelada no Portal. Quem estiver executando para no próximo passo.</>,
      confirmLabel: 'Cancelar atividade',
      cancelLabel: 'Voltar',
      tone: 'danger',
      icon: 'fa-ban',
    })
    if (!ok) return
    try {
      await cancelExecution.mutateAsync({ executionId: a.lastExecutionId, reason: `Cancelada pelo operador na tela de Atividades (${a.code}).` })
      toast.success('Atividade cancelada', `${a.code} foi cancelada no Portal.`)
    } catch (e) {
      toast.error('Falha ao cancelar', apiErrorMessage(e, 'Tente novamente em instantes.'))
    }
  }

  const handleExecute = (a: ActivityDto) => {
    setLaunchTarget(a)
  }

  return (
    <div>
      {/* Cabecalho */}
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orchestrator</li>
          <li>Atividades</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Atividades</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching && <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>}
              {!isFetching && data && <>{data.total} registro{data.total !== 1 ? 's' : ''}</>}
            </div>
            <PoButton className="btn-mini brand" onClick={() => void startCreate()} disabled={checkingSync}>
              {checkingSync
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Verificando…</>
                : <><i className="fa-solid fa-plus"></i> Nova atividade</>}
            </PoButton>
          </div>
        </div>
      </div>

      {/* KPIs */}
      <div className="kpi-row act-summary">
        <KpiCard icon="fa-clock" iconColor="var(--fg3)">
          <div className="stat-kicker">Pendentes</div>
          <div className="stat-value">{kpis.pendente}</div>
        </KpiCard>
        <KpiCard icon="fa-hourglass-half" iconColor="var(--tt-primary)">
          <div className="stat-kicker">Em andamento</div>
          <div className="stat-value u-t-primary">{kpis.emAndamento}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-check" iconColor="var(--st-done)">
          <div className="stat-kicker">Concluídas</div>
          <div className="stat-value u-t-done">{kpis.concluida}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-xmark" iconColor="var(--st-failed)">
          <div className="stat-kicker">Com falha</div>
          <div className="stat-value u-t-failed">{kpis.comFalha}</div>
        </KpiCard>
      </div>

      {/* Tabela */}
      <Panel
        title="Fila de atividades"
        sub={data ? `· da sua equipe · ${data.total} registro${data.total !== 1 ? 's' : ''}` : '· da sua equipe'}
        actions={
          <div className="crud-filters">
            <PoSelect
              className="crud-select"
              value={statusFilter}
              onChange={(e) => { setStatusFilter(e.target.value); setPage(1) }}
            >
              {STATUS_FILTER_OPTS.map((o) => (
                <option key={o.value + o.label} value={o.value}>{o.label}</option>
              ))}
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                placeholder="Buscar ISSUE ou título…"
                value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1) }}
              />
            </div>
          </div>
        }
      >
        {isLoading && (
          <TableSkeleton rows={PAGE_SIZE} cols={['user', 'text', 'chip', 'short', 'chip', 'text', 'right', 'text', 'text', 'actions']} />
        )}
        <div className="table-wrap" style={isLoading ? { display: 'none' } : undefined}>
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>ISSUE / Título</th>
                <th>Usuário</th>
                <th>Workflow</th>
                <th>Sprint</th>
                <th>Situação</th>
                <th>Progresso</th>
                <th className="ta-r">Tokens</th>
                <th>Criada em</th>
                <th>Finalizada em</th>
                <th className="ta-r">Ações</th>
              </tr>
            </thead>
            <tbody>
              {!allItems.length && !isLoading && (
                <tr>
                  <td colSpan={10} className="u-empty-cell">
                    {isFetching ? 'Carregando…' : 'Nenhuma atividade cadastrada ainda.'}
                  </td>
                </tr>
              )}
              {allItems.map((a) => {
                const st = activityStatus(a)
                const meta = STATUS_META[st] ?? STATUS_META['Pendente']
                const isRunning = st === 'Em andamento'
                const canCancel = !!a.lastExecutionId && CANCELLABLE.has(a.lastExecutionStatus ?? '')
                return (
                  <tr key={a.id} className={!a.isActive ? 'row-warn' : undefined}>
                    <td>
                      <span
                        className="issue-link u-pointer"
                        onClick={() => navigate(`/activities/${a.id}/live`)}
                      >{a.code}</span>
                      <small className="muted block act-title">{a.title}</small>
                      {a.projectName && (
                        <small className="muted block u-fs-10 u-mt-2">
                          <i className="fa-solid fa-folder"></i> {a.projectName}
                        </small>
                      )}
                      {!!a.subProjectNames?.length && (
                        <div className="u-row u-wrap u-gap-4 u-mt-4">
                          {a.subProjectNames.map((n) => (
                            <PoBadge key={n} className="subtag">{n}</PoBadge>
                          ))}
                        </div>
                      )}
                    </td>
                    <td className="u-fs-12">{a.executorName || '—'}</td>
                    <td>
                      {a.workflowName
                        ? <WorkflowBadge wf={a.workflowName} />
                        : <span className="muted u-fs-11">—</span>}
                    </td>
                    <td className="muted u-fs-12">{a.sprint || '—'}</td>
                    <td>
                      <PoBadge className="act-status" style={{ '--ac': meta.color } as React.CSSProperties}>
                        <i className={`fa-solid ${meta.icon}`}></i>
                        {st}
                      </PoBadge>
                    </td>
                    <td className="u-minw-120">
                      {a.stepsTotal != null && a.stepsTotal > 0 ? (
                        <div className="u-row u-items-center u-gap-8">
                          <div className="mini-prog u-flex-1">
                            <span style={{ width: Math.round(((a.stepsDone ?? 0) / a.stepsTotal) * 100) + '%' }}></span>
                          </div>
                          <span className="u-fs-11 muted-2 u-nowrap">{a.stepsDone}/{a.stepsTotal}</span>
                        </div>
                      ) : (
                        <span className="muted u-fs-11">—</span>
                      )}
                    </td>
                    <td className="ta-r u-nowrap">
                      <TokensValue value={activityTokens(a)} className="mono u-fs-12" />
                    </td>
                    <td className="muted u-fs-12">{fmtDate(a.createdAt)}</td>
                    <td className="muted u-fs-12">
                      {a.lastExecutionCompletedAt ? fmtDate(a.lastExecutionCompletedAt) : '—'}
                    </td>
                    <td className="ta-r">
                      <PoActions className="row-actions">
                        <PoButton
                          title={isRunning ? 'Já em execução' : 'Executar agora (abrir CLI)'}
                          disabled={isRunning || !a.isActive || isActivityFinished(a.lastExecutionStatus)}
                          onClick={() => handleExecute(a)}
                        >
                          <i className="fa-solid fa-play"></i>
                        </PoButton>
                        <PoButton
                          title="Abrir atividade"
                          onClick={() => navigate(`/activities/${a.id}/live`)}
                        >
                          <i className="fa-solid fa-arrow-up-right-from-square"></i>
                        </PoButton>
                        <PoButton
                          className="danger"
                          title={canCancel ? 'Cancelar atividade' : 'Sem execução em aberto para cancelar'}
                          aria-label={`Cancelar ${a.code}`}
                          disabled={!canCancel || cancelExecution.isPending}
                          onClick={() => handleCancel(a)}
                        >
                          <i className="fa-solid fa-ban"></i>
                        </PoButton>
                      </PoActions>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </PoTable>
        </div>

        {/* Paginação */}
        {totalPages > 1 && (
          <div className="panel-mini-foot u-row u-justify-between u-items-center">
            <span className="u-fs-12 muted-2">
              Página {page} de {totalPages} · {data?.total} registros
            </span>
            <div className="u-row u-gap-6">
              <PoButton className="btn-mini ghost" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                <i className="fa-solid fa-chevron-left"></i>
              </PoButton>
              <PoButton className="btn-mini ghost" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                <i className="fa-solid fa-chevron-right"></i>
              </PoButton>
            </div>
          </div>
        )}
      </Panel>

      {syncPending && (
        <SyncPendingModal
          families={driftFamilies}
          onSync={() => {
            setSyncPending(false)
            // Para o Administrador Global o lugar de resolver divergencia e a aba
            // Catalogo da tela /sync; os demais caem na aba Ambiente.
            navigate(isGlobalAdmin
              ? `/sync?tab=catalogo&returnTo=${encodeURIComponent(CREATE_RETURN_URL)}`
              : `/sync?returnTo=${encodeURIComponent(CREATE_RETURN_URL)}`)
          }}
          onContinue={() => {
            setSyncPending(false)
            setShowCreate(true)
          }}
          onClose={() => setSyncPending(false)}
        />
      )}

      {showCreate && (
        <CreateActivityModal
          onClose={() => setShowCreate(false)}
          onCreated={id => { setShowCreate(false); navigate(`/activities/${id}/live`) }}
        />
      )}

      {launchTarget && (
        <LaunchCliModal
          activity={launchTarget}
          onClose={() => setLaunchTarget(null)}
        />
      )}
    </div>
  )
}
