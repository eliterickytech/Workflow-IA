import { PoBreadcrumb, PoButton } from '../../components/po/Controls'
import { useNavigate, useParams } from 'react-router-dom'
import { useExecution } from '../../hooks/useExecutions'
import { Panel } from '../../components/widgets/Widgets'
import { WorkflowBadge } from '../../components/widgets/Widgets'
import { ExecutionStageTimeline as StepRunTimeline } from './ExecutionStageTimeline'
import { executionStageProgress, createStepSequence } from './stepSequence'
import { ExecutionGatePanel } from './ExecutionGatePanel'
import { LoopIterationsPanel } from './LoopIterationsPanel'
import { ExecutionDeliveryNotice, ExecutionStatusBadge } from './ExecutionDeliveryNotice'
import { ExecutionProgressPanel } from './ExecutionProgressPanel'
import { verdictLabel } from '../../lib/i18n'
import { totalTokens } from '../../lib/tokens'
import { TokensValue } from '../../components/widgets/TokensValue'

export function ExecutionDetail() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data: e, isLoading, isError } = useExecution(id ?? null, { refetchIntervalMs: 5_000 })

  if (isLoading) {
    return (
      <div className="page-loading">
        <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Carregando execução…
      </div>
    )
  }

  if (isError || !e) {
    return (
      <div className="panel u-mt-24">
        <div className="panel-body">
          <div className="state-block">
            <i className="fa-solid fa-triangle-exclamation"></i>
            <b>Execução não encontrada</b>
            <span>Verifique o ID ou tente novamente.</span>
          </div>
        </div>
      </div>
    )
  }

  const stepRuns = e.stepRuns ?? []
  const sequence = createStepSequence(e.plannedSteps ?? [], stepRuns)
  const progress = executionStageProgress(sequence, stepRuns)
  const done = progress.executed
  // Progresso considera o PLANO (plannedSteps), nao so os stepRuns ja criados:
  // senao a barra marca 100% enquanto ainda ha etapas planejadas por rodar (RIC-131).
  const total = sequence.orders.length
  const pct = total > 0 ? Math.round((done / total) * 100) : 0
  const running = stepRuns.filter((s) => s.startedAt && !s.endedAt).length
  const withRetry = stepRuns.filter((s) => s.retries > 0).length
  const isRunning = e.status === 'Running'

  return (
    <div>
      {/* Cabeçalho da página */}
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li><a className="u-pointer" onClick={() => navigate('/activities')}>Atividades</a></li>
          <li>{e.issue || e.id.slice(0, 8)}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Execução do Workflow</h1>
          <div className="exec-actions">
            <PoButton className="btn-mini ghost" onClick={() => navigate('/activities')}>
              <i className="fa-solid fa-arrow-left"></i> Voltar
            </PoButton>
            {isRunning && (
              <PoButton className="btn-mini ghost danger" title="Cancelar execução (em breve)" disabled>
                <i className="fa-solid fa-stop"></i> Cancelar
              </PoButton>
            )}
            <PoButton className="btn-mini ghost" disabled title="Em breve">
              <i className="fa-solid fa-rotate"></i> Reexecutar
            </PoButton>
          </div>
        </div>
      </div>

      {/* Header card */}
      <div className="exec-header panel">
        <div className="exec-hd-main">
          <div className="exec-hd-issue">
            {e.issue && <span className="exec-issue-link">{e.issue}</span>}
            {e.workflowName && <WorkflowBadge wf={e.workflowName} />}
            <ExecutionStatusBadge execution={e} />
          </div>
          {e.activity && <div className="exec-hd-title">{e.activity}</div>}
          <div className="exec-hd-sub">
            <span><i className="fa-solid fa-fingerprint"></i> <span className="mono">{e.id}</span></span>
            {e.sprint && <span><i className="fa-solid fa-flag"></i> {e.sprint}</span>}
            {e.workspace?.workingBranch && <span><i className="fa-solid fa-code-branch"></i> {e.workspace.workingBranch}</span>}
          </div>
        </div>
        <div className="exec-hd-stats">
          <div className="exec-stat">
            <small title="Etapas que iniciaram uma chamada; não representa aceite da entrega."><i className="fa-solid fa-bars-progress" aria-hidden="true" /> Etapas executadas</small>
            <b>{done}/{total} <span className="exec-stat-pct">· {pct}%</span></b>
            <div className="mini-prog lg"><span style={{ width: pct + '%' }}></span></div>
          </div>
          <div className="exec-stat">
            <small><i className="fa-solid fa-stopwatch" aria-hidden="true" /> Duração total</small>
            <b className="mono">{e.duration}</b>
          </div>
          <div className="exec-stat">
            <small><i className="fa-solid fa-coins" aria-hidden="true" /> Tokens totais</small>
            <b><TokensValue value={totalTokens(e.totalTokens, stepRuns)} /></b>
          </div>
        </div>
      </div>

      {/* Gate HITL pendente (RIC-116, fluxo A): so aparece se houver aprovacao pendente */}
      <ExecutionGatePanel executionId={e.id} stepLabel={sequence.label} />

      {/* Falha: o motivo carrega a saida da CLI, que e onde esta a causa real */}
      {e.failureReason && (
        <div className="exec-failure">
          <div className="exec-failure-head">
            <i className="fa-solid fa-circle-exclamation"></i>
            Motivo da falha
          </div>
          <pre>{e.failureReason}</pre>
        </div>
      )}

      <ExecutionDeliveryNotice execution={e} />
      <LoopIterationsPanel execution={e} />

      {/* Corpo: linha do tempo + aside */}
      <div className="exec-body">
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
          <ExecutionProgressPanel executionId={e.id} status={e.status} isQueued={e.isQueued} startedAt={e.startedAt} plannedSteps={e.plannedSteps} />
          <StepRunTimeline stepRuns={stepRuns} workflowName={e.workflowName ?? undefined} executionId={e.id} plannedSteps={e.plannedSteps} steps={e.steps} status={e.status} failureReason={e.failureReason}
            selectedSubProject={e.workspace?.subProjectName ?? (e.projects.length === 1 ? e.projects[0] : null)} />
        </Panel>

        <div className="exec-aside stack-gap">
          <Panel title="Resumo da execução">
            <div className="exec-summary">
              {e.workflowName && <div className="es-row"><span>Workflow</span><b>{e.workflowName}</b></div>}
              <div className="es-row"><span>Situação</span><ExecutionStatusBadge execution={e} /></div>
              <div className="es-row"><span>Etapas totais</span><b>{total}</b></div>
              <div className="es-row"><span>Chamadas encerradas sem falha</span><b className="u-t-done">{progress.completed}</b></div>
              <div className="es-row"><span>Em execução</span><b className="u-t-run">{running}</b></div>
              <div className="es-row"><span>Com retentativa</span><b className="u-t-retry">{withRetry}</b></div>
              {e.finalVerdict && (
                <div className="es-row u-col u-gap-4">
                  <span>Veredito final</span>
                  <small className="muted">{verdictLabel(e.finalVerdict)}</small>
                </div>
              )}
            </div>
          </Panel>

          <Panel title="Etapas deste workflow">
            <ul className="conv-list">
              {[...(e.plannedSteps ?? [])].sort((a, b) => a.order - b.order).map(step => (
                <li key={step.stepId ?? step.order} title={`Identificador no histórico: ${step.order}`}>
                  <span className="mono">{sequence.label(step.order)}</span> {step.agentName}
                </li>
              ))}
            </ul>
          </Panel>
        </div>
      </div>
    </div>
  )
}
