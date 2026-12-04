import { PoButton, PoInput } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Panel } from '../../components/widgets/Widgets'
import {
  useDecideGate,
  useGateRealtime,
  useGatesByActivity,
} from '../../hooks/useExecutionGates'
import { useExecution } from '../../hooks/useExecutions'
import type {
  ExecutionActionDto,
  ExecutionGateDto,
  ExecutionStepRunDto,
} from '../../types/api'
import { actionTypeLabel, gateNameLabel, gateStatusLabel, verdictLabel } from '../../lib/i18n'
import { apiErrorMessage } from '../../lib/api'
import { useToast } from '../../components/feedback/Feedback'

interface Props {
  activityId: string | null | undefined
  lastExecutionId: string | null | undefined
}

type TimelineItem =
  | { kind: 'step'; at: string; executionId: string; item: ExecutionStepRunDto }
  | { kind: 'gate'; at: string; executionId: string; item: ExecutionGateDto }
  | { kind: 'action'; at: string; executionId: string; item: ExecutionActionDto }

const GATE_STATUS_META: Record<string, { color: string; icon: string }> = {
  Pending:   { color: 'var(--st-running)', icon: 'fa-circle-notch fa-spin' },
  Decided:   { color: 'var(--st-done)',    icon: 'fa-circle-check' },
  Cancelled: { color: 'var(--fg3)',        icon: 'fa-ban' },
  TimedOut:  { color: 'var(--st-failed)',  icon: 'fa-hourglass-end' },
}

function fmtTime(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

function fmtDuration(seconds: number | null | undefined): string {
  if (seconds == null) return '—'
  if (seconds < 60) return `${seconds}s`
  const m = Math.floor(seconds / 60)
  const s = seconds % 60
  return `${m}m${s.toString().padStart(2, '0')}s`
}

function stepStatus(s: ExecutionStepRunDto): { color: string; icon: string; label: string } {
  if (s.failed) return { color: 'var(--st-failed)', icon: 'fa-circle-xmark', label: 'Falha' }
  if (s.endedAt) return { color: 'var(--st-done)', icon: 'fa-circle-check', label: 'Concluído' }
  return { color: 'var(--st-running)', icon: 'fa-circle-notch fa-spin', label: 'Em andamento' }
}

const MODE_META: Record<string, { icon: string; title: string }> = {
  Cli:  { icon: 'fa-terminal',   title: 'Cli (claude.exe / codex / copilot via PTY)' },
  Maf:  { icon: 'fa-microchip',  title: 'Microsoft Agent Framework (.NET runtime)' },
  Chat: { icon: 'fa-comments',   title: 'Chat humano direto' },
}

function actionStatus(a: ExecutionActionDto): { color: string; icon: string } {
  const st = (a.status || '').toLowerCase()
  if (st === 'failed' || st === 'error' || st === 'block') return { color: 'var(--st-failed)', icon: 'fa-circle-xmark' }
  if (st === 'warn') return { color: 'var(--st-running)', icon: 'fa-triangle-exclamation' }
  if (st === 'running' || st === 'pending') return { color: 'var(--st-running)', icon: 'fa-circle-notch fa-spin' }
  return { color: 'var(--st-done)', icon: 'fa-circle-check' }
}

/**
 * Acao de ROTINA da maquinaria: resolver workspace, materializar branch, build, teste,
 * destilar memoria, aplicar patch e o eco cru do backend do agente (RIC-227).
 *
 * Sao passos internos que acontecem em toda execucao e enterram, no meio delas, as duas
 * coisas que o operador realmente acompanha: a etapa do agente e o portao de aprovacao.
 * Ficam atras do "detalhes tecnicos".
 *
 * Acao que FALHOU nunca e rotina — some da lista escondida e aparece sempre. Esconder falha
 * foi como o passo de implementacao passou despercebido por dois gates inteiros na primeira
 * rodada desta atividade.
 */
function isRoutineAction(a: ExecutionActionDto): boolean {
  const status = (a.status || '').toLowerCase()
  if (status === 'failed' || status === 'error' || status === 'block') return false

  const type = (a.actionType || '').toLowerCase()
  return type.startsWith('workspace.')
    || type.startsWith('repository.')
    || type.startsWith('memory.')
    || type.startsWith('backend.')
}

function actionTypeIcon(actionType: string): string {
  if (actionType === 'Hook') return 'fa-bolt'
  if (actionType === 'Bash' || actionType === 'Command') return 'fa-terminal'
  if (actionType === 'Edit' || actionType === 'Write') return 'fa-pen-to-square'
  if (actionType === 'Read' || actionType === 'Grep') return 'fa-magnifying-glass'
  return 'fa-gear'
}

/**
 * Timeline INTEGRADA da Activity: funde stepRuns + gates + actions da
 * ultima execucao em ordem cronologica. Cada item mostra agente / subprojeto
 * / status / timestamps. Gates Pending mantem botoes de aprovacao.
 */
export function ActivityTimelinePanel({ activityId, lastExecutionId }: Props) {
  const navigate = useNavigate()
  const { data: gates, isFetching: gatesFetching } = useGatesByActivity(activityId)
  useGateRealtime(activityId)
  const { data: execution, isFetching: execFetching } = useExecution(lastExecutionId ?? null, { refetchIntervalMs: 15_000 })
  const decide = useDecideGate(activityId)
  const toast = useToast()
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const [showTechnical, setShowTechnical] = useState(false)

  const items = useMemo<TimelineItem[]>(() => {
    const out: TimelineItem[] = []
    if (execution) {
      for (const sr of execution.stepRuns ?? []) {
        out.push({ kind: 'step', at: sr.startedAt, executionId: execution.id, item: sr })
      }
      for (const ac of execution.actions ?? []) {
        if (showTechnical || !isRoutineAction(ac)) {
          out.push({ kind: 'action', at: ac.startedAt, executionId: execution.id, item: ac })
        }
      }
    }
    for (const g of gates ?? []) {
      if (!lastExecutionId || g.executionId === lastExecutionId) {
        out.push({ kind: 'gate', at: g.requestedAt, executionId: g.executionId, item: g })
      }
    }
    out.sort((a, b) => a.at.localeCompare(b.at))
    return out
  }, [execution, gates, lastExecutionId, showTechnical])

  const hiddenActions = (execution?.actions ?? []).filter(isRoutineAction).length

  if (!activityId) {
    return (
      <Panel title="Linha do tempo">
        <div className="muted u-fs-13">Nenhuma atividade selecionada.</div>
      </Panel>
    )
  }

  const handleDecide = async (gate: ExecutionGateDto, verdict: string) => {
    const comment = drafts[gate.id] || undefined
    try {
      await decide.mutateAsync({ executionId: gate.executionId, gateId: gate.id, verdict, comment })
    } catch (e) {
      toast.error('Falha ao decidir a aprovação', apiErrorMessage(e))
    }
  }

  const totalSteps = execution?.stepRuns?.length ?? 0
  const totalGates = gates?.length ?? 0
  const subtitle = [
    totalSteps && `${totalSteps} etapa${totalSteps !== 1 ? 's' : ''}`,
    totalGates && `${totalGates} aprovação${totalGates !== 1 ? 'ões' : ''}`,
    hiddenActions && !showTechnical && `${hiddenActions} técnica${hiddenActions !== 1 ? 's' : ''} oculta${hiddenActions !== 1 ? 's' : ''}`,
    (gatesFetching || execFetching) && 'atualizando',
  ].filter(Boolean).join(' · ')

  return (
    <Panel
      title="Linha do tempo"
      sub={subtitle ? `· ${subtitle}` : undefined}
      actions={
        <div className="u-row u-gap-6">
          {hiddenActions > 0 && (
            <PoButton
              className="btn-mini ghost xs"
              onClick={() => setShowTechnical(v => !v)}
              title={showTechnical
                ? 'Ocultar as acoes internas da execucao'
                : `Mostrar ${hiddenActions} acao(oes) interna(s) da execucao`}
            >
              <i className={`fa-solid ${showTechnical ? 'fa-eye-slash' : 'fa-eye'}`}></i>
              {showTechnical ? ' Ocultar técnicos' : ' Detalhes técnicos'}
            </PoButton>
          )}
          {lastExecutionId && (
            <PoButton
              className="btn-mini ghost xs"
              onClick={() => navigate(`/executions/${lastExecutionId}`)}
              title="Abrir execução"
            >
              <i className="fa-solid fa-arrow-up-right-from-square"></i> Execução
            </PoButton>
          )}
        </div>
      }
    >
      {items.length === 0 && (
        <div className="muted u-fs-13">
          Nenhuma etapa, aprovação ou ação registrada na última execução.
        </div>
      )}

      <div className="u-col u-gap-8">
        {items.map((it, idx) => {
          if (it.kind === 'step') {
            const s = it.item
            const meta = stepStatus(s)
            return (
              <div key={`s-${s.id}-${idx}`} className="gate-card" style={{ '--gc': meta.color } as React.CSSProperties}>
                <div className="u-row u-justify-between u-items-center">
                  <div className="u-row u-items-center u-gap-8">
                    <i className={`fa-solid ${meta.icon} t-gc`}></i>
                    <span className="chip soft u-fs-11">Etapa #{s.stepOrder}</span>
                    <b className="muted u-fs-13">{s.agentName}</b>
                    {s.executionMode && MODE_META[s.executionMode] && (
                      <span className="chip soft u-fs-11" title={MODE_META[s.executionMode].title}>
                        <i className={`fa-solid ${MODE_META[s.executionMode].icon}`}></i> {s.executionMode}
                      </span>
                    )}
                    {s.subProjectName && (
                      <span className="chip soft u-fs-11">
                        <i className="fa-solid fa-folder-tree"></i> {s.subProjectName}
                      </span>
                    )}
                    {s.retries > 0 && (
                      <span className="chip soft u-fs-10" title={s.lastRetryReason ?? ''}>
                        <i className="fa-solid fa-rotate"></i> {s.retries} retentativa{s.retries !== 1 ? 's' : ''}
                      </span>
                    )}
                  </div>
                  <span className="muted u-fs-11">
                    {fmtTime(s.startedAt)}{s.endedAt ? ` -> ${fmtTime(s.endedAt)} (${fmtDuration(s.durationSeconds)})` : ''}
                  </span>
                </div>
                {s.outputSummary && (
                  <pre className="gate-detail">{s.outputSummary}</pre>
                )}
              </div>
            )
          }

          if (it.kind === 'action') {
            const a = it.item
            const meta = actionStatus(a)
            return (
              <div key={`a-${a.actionId}-${idx}`} className="gate-card" style={{ '--gc': meta.color } as React.CSSProperties}>
                <div className="u-row u-justify-between u-items-center">
                  <div className="u-row u-items-center u-gap-8">
                    <i className={`fa-solid ${meta.icon} t-gc`}></i>
                    <span className="chip soft u-fs-11">
                      <i className={`fa-solid ${actionTypeIcon(a.actionType)}`}></i> {actionTypeLabel(a.actionType)}
                    </span>
                    <b className="muted u-fs-13">{a.target}</b>
                  </div>
                  <span className="muted u-fs-11">
                    {fmtTime(a.startedAt)}{a.completedAt ? ` -> ${fmtTime(a.completedAt)}` : ''}
                  </span>
                </div>
                {a.error && <pre className="gate-detail u-t-failed">{a.error}</pre>}
                {!a.error && a.output && <pre className="gate-detail">{a.output}</pre>}
              </div>
            )
          }

          const g = it.item
          const gmeta = GATE_STATUS_META[g.status] ?? GATE_STATUS_META.Pending
          const decided = g.status !== 'Pending'
          let parsedDetails: unknown = null
          if (g.details) {
            try { parsedDetails = JSON.parse(g.details) } catch { parsedDetails = g.details }
          }
          return (
            <div key={`g-${g.id}-${idx}`} className="gate-card" style={{ '--gc': gmeta.color } as React.CSSProperties}>
              <div className="u-row u-justify-between u-items-center">
                <div className="u-row u-items-center u-gap-8">
                  <i className={`fa-solid ${gmeta.icon} t-gc`}></i>
                  <span className="chip soft u-fs-11">Aprovação</span>
                  <b className="muted u-fs-13">{gateNameLabel(g.gateName)}</b>
                  <span className="muted u-fs-11">· {gateStatusLabel(g.status)}</span>
                </div>
                <span className="muted u-fs-11">
                  {fmtTime(g.requestedAt)}{g.decidedAt ? ` -> ${fmtTime(g.decidedAt)}` : ''}
                </span>
              </div>

              {parsedDetails != null && (
                <pre className="gate-detail">
                  {typeof parsedDetails === 'string' ? parsedDetails : JSON.stringify(parsedDetails, null, 2)}
                </pre>
              )}

              {decided ? (
                <div className="muted u-fs-12 u-mt-6">
                  <b className="t-gc">{verdictLabel(g.verdict)}</b>
                  {g.comment && <span> · {g.comment}</span>}
                </div>
              ) : (
                <div className="u-col u-gap-6 u-mt-8">
                  <PoInput
                    type="text"
                    placeholder="Comentário (obrigatório para Ajustar)"
                    className="form-input sm"
                    value={drafts[g.id] ?? ''}
                    onChange={(e) => setDrafts((d) => ({ ...d, [g.id]: e.target.value }))}
                  />
                  <div className="u-row u-gap-6 u-wrap">
                    <PoButton className="btn-mini brand" onClick={() => handleDecide(g, 'approved')} disabled={decide.isPending}>
                      <i className="fa-solid fa-check"></i> Aprovar
                    </PoButton>
                    <PoButton
                      className="btn-mini ghost"
                      onClick={() => handleDecide(g, 'adjust')}
                      disabled={decide.isPending || !(drafts[g.id]?.trim())}
                      title={!(drafts[g.id]?.trim()) ? 'Informe o comentário do ajuste' : undefined}
                    >
                      <i className="fa-solid fa-pen"></i> Ajustar
                    </PoButton>
                    <PoButton className="btn-mini ghost u-t-failed" onClick={() => handleDecide(g, 'rejected')} disabled={decide.isPending}>
                      <i className="fa-solid fa-xmark"></i> Rejeitar
                    </PoButton>
                  </div>
                </div>
              )}
            </div>
          )
        })}
      </div>
    </Panel>
  )
}
