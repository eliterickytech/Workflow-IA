import { PoBreadcrumb, PoButton } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useActivity } from '../../hooks/useActivities'
import { useExecution } from '../../hooks/useExecutions'
import { useActivityLiveRealtime } from '../../hooks/useActivityLiveRealtime'
import { Panel, StatusBadge, WorkflowBadge } from '../../components/widgets/Widgets'
import { ExecutionStageTimeline as StepRunTimeline } from '../Executions/ExecutionStageTimeline'
import { executionStageProgress, createStepSequence } from '../Executions/stepSequence'
import { ExecutionDeliveryNotice, ExecutionStatusBadge } from '../Executions/ExecutionDeliveryNotice'
import { deliveryIssue } from '../Executions/executionDelivery'
import { ExecutionProgressPanel } from '../Executions/ExecutionProgressPanel'
import { GateTimelinePanel } from './GateTimelinePanel'
import type { ExecutionStatus } from '../../types/api'
import { statusLabel, verdictLabel } from '../../lib/i18n'
import { totalTokens } from '../../lib/tokens'
import { TokensValue } from '../../components/widgets/TokensValue'
import { LaunchCliModal } from './LaunchCliModal'
import { isActivityFinished } from '../../lib/activityExecution'

function asStatus(s: string | null | undefined): ExecutionStatus | null {
  if (!s) return null
  const valid: ExecutionStatus[] = ['Pending', 'Running', 'Completed', 'Failed', 'Cancelled', 'AwaitingApproval', 'Rejected']
  return valid.includes(s as ExecutionStatus) ? (s as ExecutionStatus) : null
}

/**
 * Tela de monitoramento ao vivo de uma atividade em execução. Renderiza:
 *   - Cabeçalho com badge de situação, KPIs (progresso, duração, tokens)
 *   - Card destacando a etapa atual (ou a última encerrada)
 *   - GateTimelinePanel inline com botões Aprovar/Ajustar/Rejeitar
 *   - StepRunTimeline completo para auditoria
 *
 * O cache e atualizado via SignalR (useActivityLiveRealtime + useGateRealtime
 * embutido no GateTimelinePanel). useExecution roda um poll de 5s como rede
 * de seguranca caso a conexao caia.
 */
export function ActivityLivePage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  useActivityLiveRealtime(id)

  const { data: activity, isLoading: actLoading, isError: actError } = useActivity(id)
  const executionId = activity?.lastExecutionId ?? null
  const { data: execution, isLoading: execLoading } = useExecution(executionId, { refetchIntervalMs: 5_000 })

  const [launchOpen, setLaunchOpen] = useState(false)

  const stepRuns = execution?.stepRuns ?? []
  const sortedSteps = useMemo(
    () => [...stepRuns].sort(
      (a, b) => a.stepOrder - b.stepOrder || (a.turnIndex ?? 0) - (b.turnIndex ?? 0),
    ),
    [stepRuns],
  )
  const sequence = createStepSequence(execution?.plannedSteps ?? [], sortedSteps)
  const done = executionStageProgress(sequence, sortedSteps).executed
  const total = sequence.orders.length
  const pct = total > 0 ? Math.round((done / total) * 100) : 0

  const status: ExecutionStatus | null = asStatus(execution?.status)
    ?? asStatus(activity?.lastExecutionStatus)
  const pendingDelivery = status === 'Completed' && !!execution && !!deliveryIssue(execution)
  const isLive = status === 'Running' || status === 'AwaitingApproval' || status === 'Pending'
  const isTerminal = status === 'Completed' || status === 'Failed'
    || status === 'Cancelled' || status === 'Rejected'

  if (actLoading) {
    return (
      <div className="page-loading">
        <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Carregando atividade…
      </div>
    )
  }
  if (actError || !activity) {
    return (
      <div className="panel u-mt-24">
        <div className="panel-body">
          <div className="state-block">
            <i className="fa-solid fa-triangle-exclamation"></i>
            <b>Atividade não encontrada</b>
            <span>Verifique o ID ou volte para a lista.</span>
          </div>
        </div>
      </div>
    )
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li><a className="u-pointer" onClick={() => navigate('/activities')}>Atividades</a></li>
          <li>{activity.code}</li>
          <li>Ao vivo</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Execução ao vivo</h1>
          <div className="exec-actions">
            <PoButton className="btn-mini ghost" onClick={() => navigate('/activities')}>
              <i className="fa-solid fa-arrow-left"></i> Voltar
            </PoButton>
            <PoButton className="btn-mini brand" onClick={() => setLaunchOpen(true)} disabled={!activity.isActive || isLive || isActivityFinished(status) || execLoading}>
              <i className="fa-solid fa-play"></i> {executionId ? 'Reexecutar' : 'Executar'}
            </PoButton>
          </div>
        </div>
      </div>

      <div className="exec-header panel">
        <div className="exec-hd-main">
          <div className="exec-hd-issue">
            <span className="exec-issue-link">{activity.code}</span>
            {activity.workflowName && <WorkflowBadge wf={activity.workflowName} />}
            {execution ? <ExecutionStatusBadge execution={execution} /> : status && <StatusBadge status={status} lg />}
            {isLive && (
              <span className="muted u-fs-12">
                <i className="fa-solid fa-tower-broadcast u-t-primary"></i>&nbsp;ao vivo
              </span>
            )}
          </div>
          <div className="exec-hd-title">{activity.title}</div>
          <div className="exec-hd-sub">
            {!!activity.subProjectNames?.length && (
              <span><i className="fa-solid fa-folder-open"></i> Destino da atividade: {activity.subProjectNames.join(', ')}</span>
            )}
            {execution && (
              <span><i className="fa-solid fa-fingerprint"></i> <span className="mono">{execution.id}</span></span>
            )}
            {execution?.workspace?.workingBranch && (
              <span><i className="fa-solid fa-code-branch"></i> {execution.workspace.workingBranch}</span>
            )}
          </div>
        </div>
        <div className="exec-hd-stats">
          <div className="exec-stat">
            <small><i className="fa-solid fa-bars-progress" aria-hidden="true" /> Etapas executadas</small>
            <b>{done}/{total} <span className="exec-stat-pct">· {pct}%</span></b>
            <div className="mini-prog lg"><span style={{ width: pct + '%' }}></span></div>
          </div>
          <div className="exec-stat">
            <small><i className="fa-solid fa-stopwatch" aria-hidden="true" /> Duração</small>
            <b className="mono">{execution?.duration ?? '—'}</b>
          </div>
          <div className="exec-stat">
            <small><i className="fa-solid fa-coins" aria-hidden="true" /> Tokens</small>
            <b>{execution ? <TokensValue value={totalTokens(execution.totalTokens, execution.stepRuns ?? [])} /> : '—'}</b>
          </div>
        </div>
      </div>

      {execution && isLive && <ExecutionProgressPanel executionId={execution.id} status={execution.status} isQueued={execution.isQueued} startedAt={execution.startedAt} plannedSteps={execution.plannedSteps} />}

      {execution?.isQueued && (
        <div className="panel u-row u-items-center u-gap-10 u-p-12">
          <i className="fa-solid fa-list-ol u-t-primary"></i>
          <small className="muted">
            Na fila: aguardando uma vaga livre no worker para comecar. Enquanto isso ela fica
            parada de proposito, nao travada — assim que houver vaga, comeca sozinha.
          </small>
        </div>
      )}

      {isTerminal && (
        <div
          className="panel u-mt-12"
          style={pendingDelivery || status === 'Failed' || status === 'Rejected' || status === 'Cancelled'
            ? { borderLeft: '4px solid var(--st-failed, #DC2626)' }
            : { borderLeft: '4px solid var(--st-done, #16A34A)' }}
        >
          <div className="panel-body u-col u-gap-10">
            <div className="u-row u-items-center u-gap-10">
              <i className={`fa-solid fa-2x ${pendingDelivery ? 'fa-triangle-exclamation u-t-retry' : status === 'Completed' ? 'fa-circle-check u-t-done' : 'fa-circle-xmark u-t-failed'}`}></i>
              <div className="u-col u-gap-2">
                <b>{pendingDelivery ? 'Execução encerrada com pendências' : 'Execução encerrada'}</b>
                <small className="muted">
                  {pendingDelivery ? 'As chamadas terminaram, mas a entrega não foi aceita.' : `Situação final: ${statusLabel(status)}.`}
                  {execution?.finalVerdict && <> Veredito: {verdictLabel(execution.finalVerdict)}.</>}
                </small>
              </div>
            </div>

            {/* Mostra o motivo do erro (era invisivel antes) */}
            {execution?.failureReason && (
              <div className="u-col u-gap-4">
                <small className="muted u-fs-11"><i className="fa-solid fa-triangle-exclamation u-t-failed"></i>&nbsp;Motivo do erro</small>
                <pre style={{
                  margin: 0,
                  background: 'var(--silver-lighter)',
                  padding: '8px 10px',
                  borderRadius: 6,
                  fontSize: 12,
                  whiteSpace: 'pre-wrap',
                  borderLeft: '2px solid var(--st-failed, #DC2626)',
                  maxHeight: 200,
                  overflow: 'auto',
                }}>{execution.failureReason}</pre>
              </div>
            )}

            {execution?.approvalFeedback && (
              <div className="u-col u-gap-4">
                <small className="muted u-fs-11"><i className="fa-solid fa-comment-dots"></i>&nbsp;Feedback registrado</small>
                <pre style={{
                  margin: 0,
                  background: 'var(--silver-lighter)',
                  padding: '8px 10px',
                  borderRadius: 6,
                  fontSize: 12,
                  whiteSpace: 'pre-wrap',
                }}>{execution.approvalFeedback}</pre>
              </div>
            )}
          </div>
        </div>
      )}

      {/* RIC-227: anomalias do fluxo vem ANTES do painel de gate de proposito — o
          operador precisa ver que um passo nao executou agente antes de aprovar a
          continuidade, nao depois, no parecer final. */}
      {!!execution?.healthWarnings?.length && (
        <div className="panel u-mt-12" style={{ borderLeft: '4px solid var(--st-retry, #F59E0B)' }}>
          <div className="panel-body u-col u-gap-10">
            <div className="u-row u-items-center u-gap-10">
              <i className="fa-solid fa-triangle-exclamation fa-lg" style={{ color: 'var(--st-retry, #F59E0B)' }}></i>
              <div className="u-col u-gap-2">
                <b>Atenção no fluxo — {execution.healthWarnings.length} ponto(s) a conferir</b>
                <small className="muted">
                  A execução continua, mas algo saiu do esperado. Confira antes de aprovar a próxima etapa.
                </small>
              </div>
            </div>
            <ul className="u-col u-gap-6" style={{ margin: 0, paddingLeft: 18 }}>
              {execution.healthWarnings.map((w) => (
                <li key={`${w.code}-${w.target}`} className="u-fs-12">
                  <b>{w.target}</b> — {w.message}
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}

      {!executionId && (
        <div className="u-mt-12">
          <Panel title="Aguardando primeira execução">
            <div className="muted u-fs-13">
              Nenhuma execução iniciada ainda para esta atividade. Use
              &nbsp;<b>Executar</b>&nbsp; no topo para iniciar e acompanhar nesta tela.
            </div>
          </Panel>
        </div>
      )}

      {executionId && execLoading && !execution && (
        <div className="u-mt-12">
          <Panel title="Carregando execução">
            <div className="muted u-fs-13">
              <i className="fa-solid fa-circle-notch fa-spin"></i>&nbsp;
              Carregando dados da execução mais recente…
            </div>
          </Panel>
        </div>
      )}

      {execution && (
        <>
          {execution.status === 'AwaitingApproval'
            ? <GateTimelinePanel activityId={activity.id} executionId={execution.id} stepLabel={sequence.label} hideAcceptancePlans />
            : <details className="u-mt-12"><summary>Histórico de aprovações</summary>
                <GateTimelinePanel activityId={activity.id} executionId={execution.id} stepLabel={sequence.label} hideAcceptancePlans />
              </details>}
          {execution.status === 'Completed' && <ExecutionDeliveryNotice execution={execution} />}

          <div className="u-mt-12">
            <Panel
              title="Linha do tempo das etapas"
              sub={`· ${total} etapa${total !== 1 ? 's' : ''}`}
              actions={
                <span className="tl-legend">
                  <span><i className="dot done"></i>Concluída</span>
                  <span><i className="dot run"></i>Em andamento</span>
                  <span><i className="dot retry"></i>Retentativa</span>
                  <span><i className="dot fail"></i>Falha</span>
                  <span><i className="dot pend"></i>Pendente</span>
                </span>
              }
            >
              <StepRunTimeline
                activityId={activity.id}
                stepRuns={sortedSteps}
                workflowName={execution.workflowName ?? undefined}
                executionId={execution.id}
                plannedSteps={execution.plannedSteps}
                steps={execution.steps}
                status={execution.status}
                failureReason={execution.failureReason}
                selectedSubProject={execution.workspace?.subProjectName ?? (execution.projects.length === 1 ? execution.projects[0] : null)}
              />
            </Panel>
          </div>
        </>
      )}
      {launchOpen && <LaunchCliModal activity={activity} onClose={() => setLaunchOpen(false)} />}
    </div>
  )
}
