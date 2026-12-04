import { useMemo, useState } from 'react'
import {
  Background,
  Controls,
  MarkerType,
  ReactFlow,
  type Edge,
} from '@xyflow/react'
import '@xyflow/react/dist/style.css'
import { useTweaks } from '../../hooks/useTweaks'
import { useGatesByExecution } from '../../hooks/useExecutionGates'
import type { ExecutionDto } from '../../types/api'
import { StepNode, type StepNodeType } from '../Workflows/StepNode'
import {
  STEP_META,
  plannedToEditStep,
  routeKind,
  type EditStep,
} from '../Workflows/workflowGraph'

const nodeTypes = { step: StepNode }

const EDGE_ON = { field: '#00acac', default: '#94a3b8', verdict: '#f59c1a' } as const
const EDGE_OFF = '#c7d0d6'

/** Step corrente = run aberto (startedAt && !endedAt), senao o ultimo por endedAt. */
function currentOrder(execution: ExecutionDto): number | null {
  const runs = execution.stepRuns ?? []
  const open = runs.find((r) => r.startedAt && !r.endedAt)
  if (open) return open.stepOrder
  const closed = [...runs].filter((r) => r.endedAt).sort((a, b) => (a.endedAt! < b.endedAt! ? 1 : -1))
  return closed[0]?.stepOrder ?? null
}

/**
 * Grafo da execucao (RIC-131), somente leitura. Reaproveita StepNode do builder.
 * No corrente destacado; arestas percorridas (loopIterations) em cor viva, as
 * demais esmaecidas; aresta de retorno mostra o contador de iteracoes.
 * Degrada para "sem grafo" quando o snapshot e antigo (sem StepId/topologia).
 */
export function ExecutionGraph({ execution }: { execution: ExecutionDto }) {
  const { tweaks } = useTweaks()
  const { data: gates } = useGatesByExecution(execution.id)
  const [selected, setSelected] = useState<string | null>(null)

  const planned = execution.plannedSteps ?? []
  const hasTopology = planned.some((p) => p.stepId && (p.routes?.length || p.nextStepIdOnFailure))

  const steps: EditStep[] = useMemo(() => planned.map(plannedToEditStep), [planned])

  const curOrder = currentOrder(execution)
  const doneOrders = useMemo(
    () => new Set((execution.stepRuns ?? []).filter((r) => r.endedAt).map((r) => r.stepOrder)),
    [execution.stepRuns],
  )
  const gateOrders = useMemo(() => {
    const set = new Set<number>()
    for (const g of gates ?? []) {
      if (g.status === 'Pending' && g.stepOrder != null) set.add(g.stepOrder)
    }
    return set
  }, [gates])
  const verdictByStepId = useMemo(() => {
    const byOrder = new Map<number, string>()
    for (const s of execution.steps ?? []) if (s.verdict) byOrder.set(s.stepOrder, s.verdict)
    const m = new Map<string, string>()
    for (const p of planned) {
      const norm = p.order >= 10 ? p.order / 10 : p.order
      const v = byOrder.get(Math.round(norm)) ?? byOrder.get(norm)
      if (v && p.stepId) m.set(p.stepId, v)
    }
    return m
  }, [execution.steps, planned])

  const traversed = useMemo(() => {
    const set = new Set<string>()
    for (const it of execution.loopIterations ?? []) set.add(`${it.fromStepId ?? 'root'}->${it.toStepId}`)
    return set
  }, [execution.loopIterations])
  const iterCount = useMemo(() => {
    const m = new Map<string, number>()
    for (const it of execution.loopIterations ?? []) m.set(`${it.fromStepId ?? 'root'}->${it.toStepId}`, it.count)
    return m
  }, [execution.loopIterations])

  const nodes: StepNodeType[] = useMemo(() => {
    const ordered = [...steps].sort((a, b) => a.order - b.order)
    const min = ordered[0]?.order
    return ordered.map((s, i) => ({
      id: s.id,
      type: 'step',
      position: { x: 60 + i * 230, y: 90 + (i % 2) * 80 },
      selected: selected === s.id,
      data: {
        agentId: s.agentId,
        agentName: s.agentName,
        displayName: s.agentName,
        order: s.order,
        displayOrder: i + 1,
        stepType: s.stepType,
        requiresApproval: s.requiresApproval,
        timeoutMinutes: 0,
        maxRetries: 0,
        conditionalField: s.conditionalField,
        outputArtifactPath: null,
        joinPolicy: s.joinPolicy,
        routes: s.routes,
        nextStepIdOnFailure: s.nextStepIdOnFailure,
        routeCount: s.routes.length,
        isEntry: s.order === min,
        invalid: false,
        current: curOrder != null && Math.round(curOrder) === Math.round(s.order),
        traversed: doneOrders.has(s.order) || doneOrders.has(Math.round(s.order)),
        gatePending: gateOrders.has(s.order) || gateOrders.has(Math.round(s.order)),
        verdict: verdictByStepId.get(s.id) ?? null,
      },
    }))
  }, [steps, selected, curOrder, doneOrders, gateOrders, verdictByStepId])

  const edges: Edge[] = useMemo(() => {
    const orderOf = new Map(steps.map((s) => [s.id, s.order]))
    const out: Edge[] = []
    for (const s of steps) {
      s.routes.forEach((r, i) => {
        if (!r.target) return
        const key = `${s.id}->${r.target}`
        const on = traversed.has(key)
        const kind = routeKind(r)
        const isLoop = (orderOf.get(r.target) ?? 0) < s.order
        const count = iterCount.get(key) ?? 0
        const color = on ? EDGE_ON[kind] : EDGE_OFF
        const baseLabel = kind === 'default' ? 'padrão' : kind === 'verdict' ? (r.verdict ?? 'veredito') : (r.field ?? 'campo')
        const label = isLoop && count > 0 ? `↩ ${baseLabel} ×${count}` : isLoop ? `↩ ${baseLabel}` : baseLabel
        out.push({
          id: `r-${s.id}-${i}`,
          source: s.id,
          target: r.target,
          animated: on && isLoop,
          label,
          labelStyle: { opacity: on ? 1 : 0.5 },
          style: { stroke: color, strokeWidth: on ? 2.5 : 1.2, strokeDasharray: isLoop ? '6 4' : undefined, opacity: on ? 1 : 0.55 },
          markerEnd: { type: MarkerType.ArrowClosed, color },
        })
      })
      if (s.nextStepIdOnFailure) {
        const key = `${s.id}->${s.nextStepIdOnFailure}`
        const on = traversed.has(key)
        out.push({
          id: `f-${s.id}`,
          source: s.id,
          target: s.nextStepIdOnFailure,
          label: 'falha',
          style: { stroke: on ? '#ff5b57' : EDGE_OFF, strokeWidth: on ? 2.5 : 1.2, opacity: on ? 1 : 0.5 },
          markerEnd: { type: MarkerType.ArrowClosed, color: on ? '#ff5b57' : EDGE_OFF },
        })
      }
    }
    return out
  }, [steps, traversed, iterCount])

  if (planned.length === 0) {
    return <div className="u-empty-cell">Sem plano fotografado para esta execução.</div>
  }
  if (!hasTopology) {
    return (
      <div className="wf-graph-legacy">
        <i className="fa-solid fa-circle-info"></i> Execução antiga: o grafo não foi fotografado. A timeline abaixo mostra a sequência.
      </div>
    )
  }

  const sel = selected ? nodes.find((n) => n.id === selected) : null
  const selFields = sel ? (execution.steps ?? []).find((st) => Math.round(st.stepOrder) === Math.round(sel.data.order))?.fields : null

  return (
    <div className="wf-exec-graph">
      <div className="wf-exec-canvas">
        <ReactFlow
          nodes={nodes}
          edges={edges}
          nodeTypes={nodeTypes}
          colorMode={tweaks.dark ? 'dark' : 'light'}
          nodesConnectable={false}
          nodesDraggable={false}
          elementsSelectable
          onNodeClick={(_, n) => setSelected(n.id === selected ? null : n.id)}
          fitView
          proOptions={{ hideAttribution: true }}
        >
          <Background gap={16} color="var(--wf-dot, #d9e2e7)" />
          <Controls showInteractive={false} />
        </ReactFlow>
      </div>
      {sel && (
        <div className="wf-exec-detail">
          <b>{sel.data.agentName || STEP_META[sel.data.stepType].label}</b>
          <small>{STEP_META[sel.data.stepType].label}{sel.data.verdict ? ` · veredito: ${sel.data.verdict}` : ''}</small>
          {selFields && Object.keys(selFields).length > 0 && (
            <div className="wf-exec-fields">
              {Object.entries(selFields).map(([k, v]) => (
                <div key={k}><span>{k}</span> {v.join(', ')}</div>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  )
}
