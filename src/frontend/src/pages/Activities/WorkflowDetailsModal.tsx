import { PoDialog } from '../../components/po/Dialog'
import { PoButton } from '../../components/po/Controls'
import type { ExecutionPlannedStepDto } from '../../types/api'

interface Props {
  workflowName: string
  plannedSteps: ExecutionPlannedStepDto[]
  onClose: () => void
}

/**
 * Popup com o esqueleto do workflow executado: lista os plannedSteps
 * (snapshot fotografado na criação da execução). Indica quais etapas têm
 * portão de aprovação e o tipo da etapa quando informado.
 */
export function WorkflowDetailsModal({ workflowName, plannedSteps, onClose }: Props) {
  const sorted = [...plannedSteps].sort((a, b) => a.order - b.order)

  return (
    <div className="modal-scrim" onClick={onClose}>
      <PoDialog className="modal w-620" onClick={(e) => e.stopPropagation()}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className="fa-solid fa-diagram-project"></i> Workflow: {workflowName}
          </h2>
          <PoButton className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>

        <div className="modal-body u-col u-gap-10">
          {sorted.length === 0 ? (
            <div className="muted u-fs-13">
              Nenhuma etapa planejada foi registrada para esta execução.
            </div>
          ) : (
            <div className="u-col u-gap-8">
              {sorted.map((s, i) => (
                <div
                  key={`${s.order}-${i}`}
                  className="gate-card"
                  style={{ '--gc': 'var(--st-running)' } as React.CSSProperties}
                >
                  <div className="u-row u-items-center u-justify-between">
                    <div className="u-row u-items-center u-gap-8">
                      <span className="chip soft u-fs-11">#{s.order}</span>
                      <b className="muted u-fs-13">{s.agentName}</b>
                      {s.stepType && (
                        <span className="chip soft u-fs-10">{s.stepType}</span>
                      )}
                    </div>
                    {s.requiresApproval && (
                      <span className="chip soft u-fs-11">
                        <i className="fa-solid fa-shield-halved"></i> Aprovação
                      </span>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="modal-foot">
          <PoButton className="btn-mini ghost" onClick={onClose}>Fechar</PoButton>
        </div>
      </PoDialog>
    </div>
  )
}
