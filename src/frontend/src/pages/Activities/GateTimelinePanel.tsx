import { PoButton, PoInput } from '../../components/po/Controls'
import { useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { useDecideGate, useGateRealtime, useGatesByActivity } from '../../hooks/useExecutionGates'
import type { ExecutionGateDto } from '../../types/api'
import { Panel } from '../../components/widgets/Widgets'
import { gateNameLabel, gateDetailsLabel, gateStatusLabel, verdictLabel } from '../../lib/i18n'
import { apiErrorMessage } from '../../lib/api'
import { useToast } from '../../components/feedback/Feedback'
import { GateWaitTime } from '../Executions/GateWaitTime'
import { AcceptancePlanGate, acceptancePlanDetails, defaultApprovedCriteria } from './AcceptancePlanGate'

interface Props {
  activityId: string | null | undefined
  executionId?: string
  stepLabel?: (order: number) => string
  planOnlyStepOrder?: number
  hideAcceptancePlans?: boolean
  embedded?: boolean
}

function GateFrame({ title, sub, embedded, children }: { title: string; sub?: string; embedded?: boolean; children: ReactNode }) {
  return embedded ? <div>{children}</div> : <Panel title={title} sub={sub}>{children}</Panel>
}

const STATUS_META: Record<string, { color: string; icon: string }> = {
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

/** Agrupa portões de aprovação por execução, ordenando execuções da mais
 * recente para a mais antiga e os portões de cada execução em ordem
 * cronológica de solicitação. */
function groupByExecution(gates: ExecutionGateDto[]) {
  const byExec = new Map<string, ExecutionGateDto[]>()
  for (const g of gates) {
    const arr = byExec.get(g.executionId) ?? []
    arr.push(g)
    byExec.set(g.executionId, arr)
  }
  const groups = [...byExec.entries()].map(([executionId, list]) => ({
    executionId,
    gates: [...list].sort((a, b) => a.requestedAt.localeCompare(b.requestedAt)),
  }))
  // Execucao mais recente primeiro (maior requestedAt entre seus gates).
  groups.sort((a, b) => {
    const la = a.gates[a.gates.length - 1]?.requestedAt ?? ''
    const lb = b.gates[b.gates.length - 1]?.requestedAt ?? ''
    return lb.localeCompare(la)
  })
  return groups
}

/**
 * Linha do tempo interativa de TODOS os portões de aprovação da atividade
 * (somando todas as execuções), agrupados por execução. Atualiza em tempo
 * real via SignalR. Os botões acionam POST /decide e o hook do workflow
 * (em polling) vê a decisão e a CLI continua.
 */
export function GateTimelinePanel({ activityId, executionId, stepLabel, planOnlyStepOrder, hideAcceptancePlans, embedded }: Props) {
  const navigate = useNavigate()
  const { data: gates, isFetching } = useGatesByActivity(activityId)
  useGateRealtime(activityId)
  const decide = useDecideGate(activityId)
  const toast = useToast()
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const [scopeSelections, setScopeSelections] = useState<Record<string, string[]>>({})

  if (!activityId) {
    return (
      <Panel title="Linha do tempo">
        <div className="muted u-fs-13">
          Nenhuma atividade selecionada.
        </div>
      </Panel>
    )
  }

  const handleDecide = async (gate: ExecutionGateDto, verdict: string) => {
    const comment = drafts[gate.id] || undefined
    const plan = acceptancePlanDetails(gate.details)
    const approvedCriterionIds = verdict === 'approved' && plan ? scopeSelections[gate.id] ?? defaultApprovedCriteria(plan) : undefined
    try {
      await decide.mutateAsync({ executionId: gate.executionId, gateId: gate.id, verdict, comment,
        ...(approvedCriterionIds ? { approvedCriterionIds } : {}) })
    } catch (e) {
      toast.error('Falha ao decidir a aprovação', apiErrorMessage(e))
    }
  }

  const visible = gates?.filter(g => planOnlyStepOrder !== undefined
    ? g.executionId === executionId && g.stepOrder === planOnlyStepOrder && !!acceptancePlanDetails(g.details)
    : !hideAcceptancePlans || !acceptancePlanDetails(g.details))
  const total = visible?.length ?? 0
  const groups = visible ? groupByExecution(visible) : []
  if (planOnlyStepOrder !== undefined && total === 0) return null
  if (hideAcceptancePlans && gates && total === 0) return null

  return (
    <GateFrame embedded={embedded}
      title="Linha do tempo"
      sub={isFetching ? '· atualizando' : (gates ? `· ${total} aprovação${total !== 1 ? 'ões' : ''}` : undefined)}
    >
      {(!visible || visible.length === 0) && (
        <div className="muted u-fs-13">
          Nenhuma aprovação registrada ainda. Quando um agente do workflow chamar <code>request-approval</code>, ela aparece aqui.
        </div>
      )}

      <div className="u-col u-gap-16">
        {groups.map((grp, gi) => (
          <div key={grp.executionId} className="u-col u-gap-8">
            {groups.length > 1 && (
              <div className="u-row u-items-center u-justify-between">
                <span className="form-label u-mb-0">
                  Execução {gi === 0 ? '· mais recente' : `#${groups.length - gi}`}
                  <span className="muted u-fs-10"> · {grp.gates.length} aprovação{grp.gates.length !== 1 ? 'ões' : ''}</span>
                </span>
                <PoButton
                  className="btn-mini ghost xs"
                  onClick={() => navigate(`/executions/${grp.executionId}`)}
                  title="Ver execução"
                >
                  <i className="fa-solid fa-arrow-up-right-from-square"></i>
                </PoButton>
              </div>
            )}
            {grp.gates.map((g) => {
              const meta = STATUS_META[g.status] ?? STATUS_META.Pending
              const decided = g.status !== 'Pending'
              const plan = acceptancePlanDetails(g.details)
              const selected = plan ? g.approvedCriterionIds ?? scopeSelections[g.id] ?? defaultApprovedCriteria(plan) : []
              let parsedDetails: unknown = null
              if (g.details) {
                try { parsedDetails = JSON.parse(g.details) } catch { parsedDetails = g.details }
              }
              return (
                <div key={g.id} className="gate-card" style={{ '--gc': meta.color } as React.CSSProperties}>
                  <div className="u-row u-justify-between u-items-center">
                    <div className="u-row u-items-center u-gap-8">
                      <i className={`fa-solid ${meta.icon} t-gc`}></i>
                      <b className="muted u-fs-13">{plan ? 'Item 2 · Aprovar plan.md' : gateNameLabel(g.gateName, g.executionId === executionId ? stepLabel : undefined)}</b>
                      <span className="muted u-fs-11">· {gateStatusLabel(g.status)}</span>
                    </div>
                    <span className="muted u-fs-11">
                      {fmtTime(g.requestedAt)}{g.decidedAt ? ` -> ${fmtTime(g.decidedAt)}` : ''}
                    </span>
                  </div>

                  <GateWaitTime gate={g} />
                  {plan && <AcceptancePlanGate plan={plan} selected={selected}
                    onChange={ids => setScopeSelections(current => ({ ...current, [g.id]: ids }))} disabled={decided || decide.isPending} />}
                  {!plan && parsedDetails != null && (
                    <pre className="gate-detail">
                      {typeof parsedDetails === 'string' ? gateDetailsLabel(parsedDetails, g.executionId === executionId ? stepLabel : undefined) : JSON.stringify(parsedDetails, null, 2)}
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
                        <PoButton
                          className="btn-mini brand"
                          onClick={() => handleDecide(g, 'approved')}
                          disabled={decide.isPending || !!plan && plan.criteria.length > 0 && selected.length === 0}
                        >
                          <i className="fa-solid fa-check"></i> {plan ? 'Aprovar CAs selecionados' : 'Aprovar'}
                        </PoButton>
                        <PoButton
                          className="btn-mini ghost"
                          onClick={() => handleDecide(g, 'adjust')}
                          disabled={decide.isPending || !(drafts[g.id]?.trim())}
                          title={!(drafts[g.id]?.trim()) ? 'Informe o comentário do ajuste' : undefined}
                        >
                          <i className="fa-solid fa-pen"></i> Ajustar
                        </PoButton>
                        <PoButton
                          className="btn-mini ghost u-t-failed"
                          onClick={() => handleDecide(g, 'rejected')}
                          disabled={decide.isPending}
                        >
                          <i className="fa-solid fa-xmark"></i> Rejeitar
                        </PoButton>
                      </div>
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        ))}
      </div>
    </GateFrame>
  )
}
