import { Handle, Position, type Node, type NodeProps } from '@xyflow/react'

export interface TerminalNodeData extends Record<string, unknown> {
  kind: 'start' | 'end'
  label: string
}

export type TerminalNodeType = Node<TerminalNodeData, 'terminal'>

/**
 * Terminal do fluxograma (Inicio / Fim). Nao e passo do workflow: e so a ancora
 * de leitura que fecha o diagrama nas duas pontas.
 */
export function TerminalNode({ data }: NodeProps<TerminalNodeType>) {
  const isStart = data.kind === 'start'
  return (
    <div className={`wf-term ${data.kind}`}>
      {!isStart && <Handle type="target" position={Position.Left} className="wf-h" />}
      <i className={`fa-solid ${isStart ? 'fa-play' : 'fa-flag-checkered'}`}></i>
      {data.label}
      {isStart && <Handle id="route" type="source" position={Position.Right} className="wf-h ok" />}
    </div>
  )
}
