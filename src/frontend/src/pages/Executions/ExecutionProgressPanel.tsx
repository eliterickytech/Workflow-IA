import { useEffect, useState } from 'react'
import { useExecutionProgress, type ExecutionProgressRun } from '../../hooks/useExecutionProgress'
import type { ExecutionPlannedStepDto, ExecutionStatus } from '../../types/api'
import { createStepSequence } from './stepSequence'

const phaseLabels: Record<string, string> = {
  RegisteringStep: 'Registrando início da etapa',
  WaitingForSlot: 'Aguardando vaga para executar a etapa',
  PreparingWorkspace: 'Preparando ambiente da etapa',
  LoadingInstructions: 'Carregando instruções e regras',
  RetrievingKnowledge: 'Consultando conhecimento do projeto',
  IndexingRepository: 'Localizando arquivos no repositório',
  CollectingTools: 'Preparando contexto das ferramentas',
  BuildingPrompt: 'Montando contexto do agente',
  PreparingAgent: 'Preparando agente e conexão',
  WaitingForModel: 'Aguardando resposta do modelo',
  StartingCli: 'Iniciando CLI',
  WaitingForOutput: 'Aguardando eventos do agente',
  Executing: 'Executando agente',
  SavingResult: 'Validando e salvando resultado',
}

function elapsed(start: string, end: number) {
  const seconds = Math.max(0, Math.floor((end - Date.parse(start)) / 1_000))
  if (!Number.isFinite(seconds)) return 'Indisponivel'
  return seconds < 60 ? `${seconds}s` : `${Math.floor(seconds / 60)}min ${seconds % 60}s`
}

function ProgressRun({ run, now, active, position }: { run: ExecutionProgressRun; now: number; active: boolean; position?: string }) {
  const end = run.endedAt ? Date.parse(run.endedAt) : active ? now : Date.parse(run.updatedAt)
  const stale = active && now - Date.parse(run.updatedAt) >= 30_000
  return (
    <div className="u-col u-gap-10">
      <div className="u-row u-gap-10 u-items-center" style={{ flexWrap: 'wrap' }}>
        <b title={`Identificador no histórico: ${run.stepOrder}`}>Etapa {position ?? run.stepOrder} · {run.agentName}</b>
        <span className="muted">{elapsed(run.startedAt, end)}</span>
        <span className="muted">{run.toolCalls} chamadas de ferramenta reconhecidas</span>
      </div>
      {run.activeAgentName && run.activeAgentName !== run.agentName && <small>Agente observado: {run.activeAgentName}</small>}
      {run.cli && <div className="u-col u-gap-10" aria-label="Execucao da CLI">
        <small>{run.cli.tool} · Motor {run.cli.engine} · Modelo solicitado: {run.cli.requestedModel ?? 'padrao da CLI'}</small>
        <small>Canal: {run.cli.channel === 'Remote' ? 'Remoto' : 'Local'} · Executor: {run.cli.executor}</small>
        <small>Creditos Kiro: {run.cli.credits == null ? 'nao medidos' : run.cli.credits.toLocaleString('pt-BR', { maximumFractionDigits: 6 })}</small>
        {run.cli.externalSessionId && <small>Sessao externa: {run.cli.externalSessionId}</small>}
      </div>}
      <div>{run.endedAt ? (run.status === 'Finished' ? 'Tentativa encerrada' : run.status === 'Cancelled' ? 'Tentativa cancelada' : 'Tentativa interrompida') : <>{!active && 'Último estado registrado: '}{phaseLabels[run.phase] ?? 'Etapa em andamento'}</>}</div>
      {run.currentAction && <small>Última ação observada: {run.currentAction}</small>}
      <small className="muted">
        Último evento registrado: <time dateTime={run.updatedAt}>{new Date(run.updatedAt).toLocaleTimeString('pt-BR')}</time>
        {active && <> · há {elapsed(run.updatedAt, now)}</>}
      </small>
      {stale && <small role="status">Sem novos eventos há {elapsed(run.updatedAt, now)}. A ausência de eventos não confirma travamento.</small>}
      {run.cliStartedAt && <small className="muted">
        Primeira saída da CLI: {run.firstOutputAt
          ? elapsed(run.cliStartedAt, Date.parse(run.firstOutputAt))
          : run.endedAt || !active ? 'não observada' : `aguardando ha ${elapsed(run.cliStartedAt, now)}`}
      </small>}
      {run.cliStartedAt && run.firstResponseAt && <small className="muted">
        Primeiro evento do modelo: {elapsed(run.cliStartedAt, Date.parse(run.firstResponseAt))}
      </small>}
      <details>
        <summary>Tempo por fase desta tentativa</summary>
        {!!run.omittedPhases && <small>Exibindo as últimas 64 fases; {run.omittedPhases} anteriores omitidas.</small>}
        <ul>{run.phases.map((phase, index) => <li key={index}>
          {phaseLabels[phase.name] ?? phase.name}: {elapsed(phase.startedAt, phase.endedAt ? Date.parse(phase.endedAt) : end)}
        </li>)}</ul>
      </details>
    </div>
  )
}

export function ExecutionProgressPanel({ executionId, status, isQueued, startedAt, plannedSteps }: {
  executionId: string; status: ExecutionStatus; isQueued?: boolean; startedAt: string; plannedSteps?: ExecutionPlannedStepDto[] | null
}) {
  const live = status === 'Running' || status === 'Pending'
  const { data: runs, isError, isLoading, isFetching } = useExecutionProgress(executionId, live)
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!live) return
    const timer = window.setInterval(() => setNow(Date.now()), 1_000)
    return () => window.clearInterval(timer)
  }, [live])
  const terminal = ['Completed', 'Failed', 'Cancelled', 'Rejected'].includes(status)
  const activeRuns = (runs ?? []).filter(run => !run.endedAt)
  const visible = !terminal && activeRuns.length ? activeRuns : (runs ?? []).slice(-1)
  const firstRun = runs?.[0]
  const sequence = plannedSteps?.length ? createStepSequence(plannedSteps, runs ?? []) : null

  return (
    <section className="panel u-mt-12" aria-label="Progresso da execução">
      <div className="panel-body u-col u-gap-10">
        <b>O que está acontecendo</b>
        {status === 'AwaitingApproval' && <div>Aguardando sua aprovação para continuar.</div>}
        {isQueued && !terminal && <div>Na fila do worker · tempo desde a solicitação: {elapsed(startedAt, now)}</div>}
        {isError && <small role="alert">Não foi possível atualizar o progresso. Os dados exibidos podem estar desatualizados.</small>}
        {isLoading && <small className="muted">Consultando progresso...</small>}
        {!isLoading && !isError && !visible.length && <small className="muted">
          {live ? 'Aguardando o primeiro evento de progresso. O estado da execução continua na linha do tempo.' : 'Esta execução não possui medições de progresso.'}
        </small>}
        {firstRun && <small className="muted">
          Antes da primeira etapa: {elapsed(startedAt, Date.parse(firstRun.startedAt))} (inclui fila e preparação inicial).
        </small>}
        {visible.map(run => <ProgressRun key={run.runId} run={run} now={now} active={live && !run.endedAt} position={sequence?.label(run.stepOrder)} />)}
        {(runs?.length ?? 0) > visible.length && <details>
          <summary>Ver tentativas anteriores e seus tempos</summary>
          <div className="u-col u-gap-10">
            {runs?.filter(run => !visible.includes(run)).map(run => <ProgressRun key={run.runId} run={run} now={now} active={false} position={sequence?.label(run.stepOrder)} />)}
          </div>
        </details>}
        <small className="muted">{live ? 'Consulta automática a cada 2s.' : 'Medicoes registradas durante a execução.'} {isFetching && 'Atualizando...'} Tempos de ramos paralelos podem se sobrepor.</small>
      </div>
    </section>
  )
}
