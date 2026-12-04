import { Handle, Position, type Node, type NodeProps } from '@xyflow/react'
import type { JoinPolicy, WorkflowStepType } from '../../types/api'
import { STEP_META, type EditRoute } from './workflowGraph'

export interface StepNodeData extends Record<string, unknown> {
  agentId: string
  agentName: string
  order: number
  displayOrder?: number
  stepType: WorkflowStepType
  requiresApproval: boolean
  timeoutMinutes: number
  maxRetries: number
  conditionalField: string | null
  outputArtifactPath: string | null
  joinPolicy: JoinPolicy | null
  routes: EditRoute[]
  nextStepIdOnFailure: string | null
  routeCount: number
  isEntry: boolean
  invalid: boolean
  displayName: string
  /** Modo execucao (RIC-131): no corrente, ja percorrido, gate pendente. */
  current?: boolean
  traversed?: boolean
  gatePending?: boolean
  verdict?: string | null
}

export type StepNodeType = Node<StepNodeData, 'step'>

type CSSVars = React.CSSProperties & Record<`--${string}`, string>

export function StepNode({ data, selected }: NodeProps<StepNodeType>) {
  const meta = STEP_META[data.stepType]
  const subtitle =
    data.stepType === 'ConditionalRoute' && data.conditionalField
      ? ` · ${data.conditionalField}`
      : data.stepType === 'Join' && data.joinPolicy
        ? ` · ${data.joinPolicy}`
        : data.routeCount > 0
          ? ` · ${data.routeCount} rota${data.routeCount > 1 ? 's' : ''}`
          : ''
  return (
    <div
      className={`wf-node2${selected ? ' sel' : ''}${data.invalid ? ' invalid' : ''}${data.current ? ' current' : ''}${data.traversed ? ' traversed' : ''}${data.gatePending ? ' gate' : ''}`}
      style={{ '--nc': meta.color } as CSSVars}
    >
      <Handle type="target" position={Position.Left} className="wf-h" />

      {data.isEntry && <span className="wf-entry">início</span>}
      {data.current && <span className="wf-run">▶ agora</span>}
      {data.verdict && <span className="wf-verdict">{data.verdict}</span>}
      {(data.requiresApproval || data.gatePending) && (
        <span className="wf-lock" title="Pede aprovação (gate)"><i className="fa-solid fa-lock"></i></span>
      )}

      <span className="wf-order" title={data.displayOrder ? `Identificador no histórico: ${data.order}` : undefined}>{data.displayOrder ?? data.order}</span>
      <span className="wf-av"><i className={`fa-solid ${meta.icon}`}></i></span>
      <div className="wf-nb">
        <b>{data.stepType === 'Join' ? 'Convergência' : data.displayName || 'Escolha um agente'}</b>
        <small>
          {meta.label}
          {subtitle}
        </small>
      </div>

      <Handle id="route" type="source" position={Position.Right} className="wf-h ok" style={{ top: '34%' }} title="rotas de saída" />
      <Handle id="failure" type="source" position={Position.Right} className="wf-h fail" style={{ top: '72%' }} title="falha técnica" />
    </div>
  )
}
