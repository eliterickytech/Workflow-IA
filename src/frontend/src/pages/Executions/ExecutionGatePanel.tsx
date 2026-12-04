import { PoInput, PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import {
  useGatesByExecution,
  useDecideExecutionGate,
  useExecutionGateRealtime,
} from '../../hooks/useExecutionGates'
import type { ExecutionGateDto } from '../../types/api'
import { apiErrorMessage } from '../../lib/api'
import { useToast } from '../../components/feedback/Feedback'
import { gateNameLabel, gateDetailsLabel } from '../../lib/i18n'
import { GateWaitTime } from './GateWaitTime'

const GATE_COLOR = 'var(--st-pend, #d97706)'

/**
 * Painel de gate HITL na TELA DE EXECUCAO (RIC-116, fluxo A). Mostra apenas os
 * gates PENDENTES desta execucao como botoes Aprovar / Ajustar / Rejeitar. E
 * condicional por natureza: se o step/workflow nao exigiu aprovacao, nao ha gate
 * pendente e o painel nao renderiza nada. Atualiza em tempo real via SignalR
 * (GatePending/GateDecided) e mapeia para POST /api/executions/{id}/gates/{gateId}/decide.
 */
export function ExecutionGatePanel({ executionId, stepLabel }: { executionId: string; stepLabel?: (order: number) => string }) {
  const { data: gates } = useGatesByExecution(executionId)
  useExecutionGateRealtime(executionId)
  const decide = useDecideExecutionGate(executionId)
  const toast = useToast()
  const [drafts, setDrafts] = useState<Record<string, string>>({})

  const pending = (gates ?? []).filter((g) => g.status === 'Pending')
  if (pending.length === 0) return null

  const handleDecide = async (gate: ExecutionGateDto, verdict: string) => {
    const comment = drafts[gate.id] || undefined
    try {
      await decide.mutateAsync({ gateId: gate.id, verdict, comment })
    } catch (e) {
      toast.error('Falha ao decidir a aprovação', apiErrorMessage(e))
    }
  }

  return (
    <div className="exec-gate-panel panel u-mt-16" style={{ '--gc': GATE_COLOR } as React.CSSProperties}>
      <div className="panel-head">
        <div className="u-row u-items-center u-gap-8">
          <i className="fa-solid fa-circle-pause t-gc"></i>
          <b>Aprovação necessária</b>
          <span className="muted u-fs-11">
            · {pending.length} etapa{pending.length !== 1 ? 's' : ''} aguardando decisão
          </span>
        </div>
      </div>
      <div className="panel-body u-col u-gap-12">
        {pending.map((g) => {
          let parsedDetails: unknown = null
          if (g.details) {
            try { parsedDetails = JSON.parse(g.details) } catch { parsedDetails = g.details }
          }
          return (
            <div key={g.id} className="gate-card" style={{ '--gc': GATE_COLOR } as React.CSSProperties}>
              <div className="u-row u-justify-between u-items-center">
                <div className="u-row u-items-center u-gap-8">
                  <i className="fa-solid fa-circle-pause t-gc"></i>
                  <b className="muted u-fs-13">{gateNameLabel(g.gateName, stepLabel)}</b>
                </div>
                <span className="muted u-fs-11">{new Date(g.requestedAt).toLocaleString('pt-BR')}</span>
              </div>

              <GateWaitTime gate={g} />
              {parsedDetails != null && (
                <pre className="gate-detail">
                  {typeof parsedDetails === 'string' ? gateDetailsLabel(parsedDetails, stepLabel) : JSON.stringify(parsedDetails, null, 2)}
                </pre>
              )}

              <div className="u-col u-gap-6 u-mt-8">
                <PoInput
                  type="text"
                  placeholder="Comentário (obrigatório para Ajustar)"
                  className="form-input sm"
                  value={drafts[g.id] ?? ''}
                  onChange={(ev) => setDrafts((d) => ({ ...d, [g.id]: ev.target.value }))}
                />
                <div className="u-row u-gap-6 u-wrap">
                  <PoButton
                    className="btn-mini brand"
                    onClick={() => handleDecide(g, 'approved')}
                    disabled={decide.isPending}
                  >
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
                  <PoButton
                    className="btn-mini ghost u-t-failed"
                    onClick={() => handleDecide(g, 'rejected')}
                    disabled={decide.isPending}
                  >
                    <i className="fa-solid fa-xmark"></i> Rejeitar
                  </PoButton>
                </div>
              </div>
            </div>
          )
        })}
      </div>
    </div>
  )
}
