import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoCheckbox } from '../../components/po/Controls'
import { useCallback, useMemo, useState } from 'react'
import {
  Background,
  Controls,
  MarkerType,
  MiniMap,
  ReactFlow,
  useNodesState,
  type Connection,
  type Edge,
} from '@xyflow/react'
import '@xyflow/react/dist/style.css'
import { useTweaks } from '../../hooks/useTweaks'
import { useAgents } from '../../hooks/useAgents'
import { useSkills } from '../../hooks/useSkills'
import { useTools } from '../../hooks/useTools'
import { useSaveWorkflowGraph, useWorkflow } from '../../hooks/useWorkflows'
import { apiErrorMessage } from '../../lib/api'
import { useAuth } from '../../lib/auth'
import { JOIN_POLICIES, ROUTE_OPERATORS, STEP_VERDICTS, type JoinPolicy, type RouteOperator, type WorkflowStepType } from '../../types/api'
import { StepNode, type StepNodeData, type StepNodeType } from './StepNode'
import { useToast } from '../../components/feedback/Feedback'
import { WorkflowPreviewModal } from './WorkflowPreviewModal'
import {
  STEP_META,
  routeKind,
  stepFromDto,
  toGraphPayload,
  validateGraph,
  type EditRoute,
  type EditStep,
} from './workflowGraph'

const EDGE_COLOR = {
  field: '#00acac',
  default: '#94a3b8',
  failure: '#ff5b57',
  DELIVERED: '#22b07d',
  ADJUST: '#f59c1a',
  BLOCKED: '#ff5b57',
} as const

function verdictColor(verdict: string | null): string {
  switch ((verdict ?? '').trim().toUpperCase()) {
    case 'ENTREGUE':
    case 'DELIVERED':
      return EDGE_COLOR.DELIVERED
    case 'AJUSTAR':
    case 'ADJUST':
      return EDGE_COLOR.ADJUST
    case 'BLOQUEADO':
    case 'BLOCKED':
      return EDGE_COLOR.BLOCKED
    default:
      return EDGE_COLOR.field
  }
}

/** Arestas derivadas das rotas de cada no (fonte unica = node.data). Rota de
 * retorno (alvo de ordem menor) fica tracejada e animada, distinta do avanco. */
function edgesFromNodes(nodes: StepNodeType[]): Edge[] {
  const orderOf = new Map(nodes.map((n) => [n.id, n.data.order]))
  const edges: Edge[] = []

  for (const n of nodes) {
    n.data.routes.forEach((r, i) => {
      if (!r.target) return
      const kind = routeKind(r)
      const color = kind === 'default' ? EDGE_COLOR.default : kind === 'verdict' ? verdictColor(r.verdict) : EDGE_COLOR.field
      const isLoop = (orderOf.get(r.target) ?? 0) < n.data.order
      const label = kind === 'default'
        ? 'padrão'
        : kind === 'verdict'
          ? (r.verdict ?? 'veredito')
          : r.field ?? 'campo'
      edges.push({
        id: `route-${n.id}-${i}`,
        source: n.id,
        target: r.target,
        sourceHandle: 'route',
        label: isLoop ? `↩ ${label}` : label,
        animated: isLoop,
        style: { stroke: color, strokeWidth: 2, strokeDasharray: isLoop ? '6 4' : undefined },
        markerEnd: { type: MarkerType.ArrowClosed, color },
        data: { kind },
      })
    })

    if (n.data.nextStepIdOnFailure) {
      edges.push({
        id: `failure-${n.id}`,
        source: n.id,
        target: n.data.nextStepIdOnFailure,
        sourceHandle: 'failure',
        label: 'falha',
        style: { stroke: EDGE_COLOR.failure, strokeWidth: 2 },
        markerEnd: { type: MarkerType.ArrowClosed, color: EDGE_COLOR.failure },
        data: { kind: 'failure' },
      })
    }
  }
  return edges
}

function nodeFromStep(s: EditStep, i: number): StepNodeType {
  return {
    id: s.id,
    type: 'step',
    position: { x: 60 + i * 250, y: 90 + (i % 2) * 70 },
    data: {
      agentId: s.agentId,
      agentName: s.agentName,
      displayName: s.agentName,
      order: s.order,
      stepType: s.stepType,
      requiresApproval: s.requiresApproval,
      timeoutMinutes: s.timeoutMinutes,
      maxRetries: s.maxRetries,
      conditionalField: s.conditionalField,
      outputArtifactPath: s.outputArtifactPath,
      joinPolicy: s.joinPolicy,
      routes: s.routes,
      nextStepIdOnFailure: s.nextStepIdOnFailure,
      routeCount: s.routes.length,
      isEntry: i === 0,
      invalid: false,
    },
  }
}

function stepFromNode(n: StepNodeType): EditStep {
  const d = n.data
  return {
    id: n.id,
    agentId: d.agentId,
    agentName: d.agentName,
    order: d.order,
    stepType: d.stepType,
    requiresApproval: d.requiresApproval,
    timeoutMinutes: d.timeoutMinutes,
    maxRetries: d.maxRetries,
    conditionalField: d.conditionalField,
    outputArtifactPath: d.outputArtifactPath,
    nextStepIdOnFailure: d.nextStepIdOnFailure,
    routes: d.routes,
    joinPolicy: d.joinPolicy,
  }
}

const nodeTypes = { step: StepNode }

export function WorkflowBuilder({ workflowId, onBack }: { workflowId: string; onBack: () => void }) {
  const { isAdmin } = useAuth()
  const { data: workflow, isLoading } = useWorkflow(workflowId)
  const { data: agents } = useAgents()
  const saveGraph = useSaveWorkflowGraph()
  const toast = useToast()
  const { tweaks } = useTweaks()
  const { data: skills } = useSkills()
  const { data: toolsCatalog } = useTools()

  const [nodes, setNodes, onNodesChange] = useNodesState<StepNodeType>([])
  const [loaded, setLoaded] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [ok, setOk] = useState(false)
  const [preview, setPreview] = useState<EditStep[] | null>(null)

  if (workflow && !loaded) {
    const steps = (workflow.steps ?? []).map(stepFromDto).sort((a, b) => a.order - b.order)
    setNodes(steps.map(nodeFromStep))
    setLoaded(true)
  }

  const agentLabelById = useMemo(() => {
    const m = new Map<string, string>()
    agents?.forEach((a) => m.set(a.id, a.displayName || a.name))
    return m
  }, [agents])

  const flowNodes = useMemo(() => {
    if (nodes.length === 0) return nodes
    const min = Math.min(...nodes.map((n) => n.data.order))
    return nodes.map((n) => {
      const isEntry = n.data.order === min
      const displayName = agentLabelById.get(n.data.agentId) || n.data.agentName
      const routeCount = n.data.routes.length
      return n.data.isEntry === isEntry && n.data.displayName === displayName && n.data.routeCount === routeCount
        ? n
        : { ...n, data: { ...n.data, isEntry, displayName, routeCount } }
    })
  }, [nodes, agentLabelById])

  const flowEdges = useMemo(() => edgesFromNodes(flowNodes), [flowNodes])

  const selected = nodes.find((n) => n.selected) ?? null

  const agentById = useMemo(() => new Map((agents ?? []).map((a) => [a.id, a] as const)), [agents])
  const skillName = useMemo(() => new Map((skills ?? []).map((s) => [s.id, s.name] as const)), [skills])
  const toolName = useMemo(() => new Map((toolsCatalog ?? []).map((t) => [t.id, t.displayName || t.name] as const)), [toolsCatalog])
  const capabilities = selected
    ? {
        skills: (agentById.get(selected.data.agentId)?.skills ?? []).map((s) => skillName.get(s.skillId) ?? '…'),
        tools: (agentById.get(selected.data.agentId)?.tools ?? []).map((t) => toolName.get(t.toolId) ?? '…'),
      }
    : { skills: [] as string[], tools: [] as string[] }

  const stepOptions = useMemo(
    () => [...nodes].sort((a, b) => a.data.order - b.data.order).map((n) => ({
      id: n.id,
      label: `#${n.data.order} ${agentLabelById.get(n.data.agentId) || n.data.agentName || STEP_META[n.data.stepType].label}`,
    })),
    [nodes, agentLabelById],
  )

  // Campos estruturados declarados pelos agentes usados no workflow (RIC-151, F-02):
  // a rota por Campo os oferece em dropdown, em vez de texto livre. Uniao por nome.
  const knownFields = useMemo(() => {
    const byName = new Map<string, string[]>()
    for (const n of nodes) {
      const ag = agentById.get(n.data.agentId)
      for (const f of ag?.fields ?? []) {
        if (f.name && !byName.has(f.name)) byName.set(f.name, f.allowedValues ?? [])
      }
    }
    return [...byName.entries()].map(([name, allowedValues]) => ({ name, allowedValues }))
  }, [nodes, agentById])

  const patchNode = useCallback(
    (id: string, patch: Partial<StepNodeData>) =>
      setNodes((nds) => nds.map((n) => (n.id === id ? { ...n, data: { ...n.data, ...patch } } : n))),
    [setNodes],
  )

  const addStep = useCallback(
    (stepType: WorkflowStepType) => {
      const id = crypto.randomUUID()
      setNodes((nds) => {
        const order = nds.length ? Math.max(...nds.map((n) => n.data.order)) + 1 : 1
        const node: StepNodeType = {
          id,
          type: 'step',
          position: { x: 120 + nds.length * 40, y: 100 + nds.length * 34 },
          data: {
            agentId: '', agentName: '', displayName: '', order, stepType,
            requiresApproval: false, timeoutMinutes: 30, maxRetries: 0,
            conditionalField: null, outputArtifactPath: null,
            joinPolicy: stepType === 'Join' ? 'AllOf' : null,
            routes: [], nextStepIdOnFailure: null, routeCount: 0,
            isEntry: nds.length === 0, invalid: false,
          },
        }
        return [...nds, node]
      })
    },
    [setNodes],
  )

  const deleteSelected = useCallback(() => {
    if (!selected) return
    const gone = selected.id
    setNodes((nds) =>
      nds
        .filter((n) => n.id !== gone)
        .map((n) => ({
          ...n,
          data: {
            ...n.data,
            routes: n.data.routes.filter((r) => r.target !== gone),
            nextStepIdOnFailure: n.data.nextStepIdOnFailure === gone ? null : n.data.nextStepIdOnFailure,
          },
        })),
    )
  }, [selected, setNodes])

  const onConnect = useCallback(
    (c: Connection) => {
      if (!c.source || !c.target) return
      const source = c.source
      const target = c.target
      if (c.sourceHandle === 'failure') {
        patchNode(source, { nextStepIdOnFailure: target })
        return
      }
      // Handle de rota: adiciona uma rota de campo incompleta; o inspetor completa.
      setNodes((nds) =>
        nds.map((n) => {
          if (n.id !== source) return n
          const isLoop = (nds.find((x) => x.id === target)?.data.order ?? 0) < n.data.order
          const route: EditRoute = isLoop
            ? { field: null, operator: 'Equals', value: null, target, isDefault: false, verdict: 'AJUSTAR', maxIterations: 3 }
            : { field: '', operator: 'Contains', value: '', target, isDefault: false, verdict: null, maxIterations: 0 }
          return { ...n, data: { ...n.data, routes: [...n.data.routes, route] } }
        }),
      )
    },
    [patchNode, setNodes],
  )

  const onSave = useCallback(async () => {
    const steps = nodes.map(stepFromNode)
    const { errors, byStep } = validateGraph(steps)
    setNodes((nds) => nds.map((n) => ({ ...n, data: { ...n.data, invalid: !!byStep[n.id]?.length } })))
    if (errors.length) { setError(errors[0]); setOk(false); toast.error('Falha ao salvar', errors[0]); return }
    setError(null)
    try {
      await saveGraph.mutateAsync({ id: workflowId, payload: { steps: toGraphPayload(steps) } })
      setOk(true)
      setTimeout(() => setOk(false), 2500)
      toast.success('Fluxo salvo', 'As alterações do workflow foram salvas.')
    } catch (e) {
      setOk(false)
      const msg = apiErrorMessage(e)
      setError(msg)
      toast.error('Falha ao salvar', msg)
    }
  }, [nodes, saveGraph, workflowId, setNodes, toast])

  const openPreview = useCallback(() => setPreview(nodes.map(stepFromNode)), [nodes])

  if (isLoading) return <div className="u-empty-cell">Carregando…</div>

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li><a onClick={onBack} className="u-pointer">Workflows</a></li>
          <li>{workflow?.name ?? 'Workflow'}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1"><i className="fa-solid fa-diagram-project"></i> {workflow?.name}</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <PoButton className="btn-mini ghost" onClick={onBack}><i className="fa-solid fa-arrow-left"></i> Voltar</PoButton>
            <PoButton className="btn-mini ghost" onClick={openPreview}><i className="fa-solid fa-play"></i> Pré-visualizar</PoButton>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={onSave} disabled={saveGraph.isPending}>
                {saveGraph.isPending
                  ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                  : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
            )}
          </div>
        </div>
      </div>

      {error && <div className="modal-warn u-mb-10"><i className="fa-solid fa-triangle-exclamation"></i> {error}</div>}
      {ok && <div className="wf-ok u-mb-10"><i className="fa-solid fa-check"></i> Fluxo salvo.</div>}

      <div className="wf-builder2">
        <div className="wf-palette">
          <div className="wf-palette-title">Adicionar passo</div>
          {(['Normal', 'GroupChat', 'ConditionalRoute', 'Join'] as WorkflowStepType[]).map((t) => (
            <PoButton key={t} className="wf-palette-item" onClick={() => addStep(t)} style={{ borderLeftColor: STEP_META[t].color }}>
              <span className="wf-palette-ic" style={{ background: STEP_META[t].color }}><i className={`fa-solid ${STEP_META[t].icon}`}></i></span>
              <span><b>{STEP_META[t].label}</b><small>{t}</small></span>
            </PoButton>
          ))}
          <div className="wf-palette-hint">
            <i className="fa-solid fa-circle-info"></i> Arraste a alça <b style={{ color: EDGE_COLOR.field }}>de rota</b> para criar uma condição (edite no inspetor) ou a <b style={{ color: EDGE_COLOR.failure }}>vermelha</b> para falha. Aresta <b style={{ color: EDGE_COLOR.ADJUST }}>tracejada</b> = loop.
          </div>
        </div>

        <div className="wf-canvas2">
          <ReactFlow
            nodes={flowNodes}
            edges={flowEdges}
            onNodesChange={onNodesChange}
            onConnect={onConnect}
            nodeTypes={nodeTypes}
            colorMode={tweaks.dark ? 'dark' : 'light'}
            fitView
            proOptions={{ hideAttribution: true }}
            defaultEdgeOptions={{ markerEnd: { type: MarkerType.ArrowClosed } }}
          >
            <Background gap={16} color="var(--wf-dot, #d9e2e7)" />
            <Controls showInteractive={false} />
            <MiniMap pannable zoomable nodeColor={(n) => STEP_META[(n.data as StepNodeType['data']).stepType].color} />
          </ReactFlow>
        </div>

        <div className="wf-inspector">
          {!selected ? (
            <div className="wf-inspector-empty"><i className="fa-solid fa-arrow-pointer"></i> Selecione um passo para editar.</div>
          ) : (
            <StepInspector
              node={selected}
              agents={(agents ?? []).map((a) => ({
                id: a.id,
                name: a.name,
                displayName: a.displayName,
                subAgentCount: a.subAgentIds?.length ?? 0,
              }))}
              stepOptions={stepOptions.filter((o) => o.id !== selected.id)}
              knownFields={knownFields}
              capabilities={capabilities}
              onChange={(patch) => patchNode(selected.id, patch)}
              onDelete={deleteSelected}
            />
          )}
        </div>
      </div>

      {preview && (
        <WorkflowPreviewModal
          name={workflow?.name ?? 'Workflow'}
          steps={preview}
          onClose={() => setPreview(null)}
        />
      )}
    </div>
  )
}

const OPERATOR_LABEL: Record<RouteOperator, string> = {
  Equals: 'Igual a',
  NotEquals: 'Diferente de',
  Contains: 'Contém',
  NotContains: 'Não contém',
  Exists: 'Existe',
  NotExists: 'Não existe',
  GreaterThanOrEqual: 'Maior ou igual a (número)',
  GreaterThan: 'Maior que (número)',
  LessThanOrEqual: 'Menor ou igual a (número)',
  LessThan: 'Menor que (número)',
}

function StepInspector({
  node,
  agents,
  stepOptions,
  knownFields,
  capabilities,
  onChange,
  onDelete,
}: {
  node: StepNodeType
  agents: { id: string; name: string; displayName: string; subAgentCount?: number }[]
  stepOptions: { id: string; label: string }[]
  knownFields: { name: string; allowedValues: string[] }[]
  capabilities: { skills: string[]; tools: string[] }
  onChange: (patch: Partial<StepNodeData>) => void
  onDelete: () => void
}) {
  const d = node.data
  const isJoin = d.stepType === 'Join'

  const invocations =
    d.stepType === 'GroupChat'
      ? (agents.find((a) => a.id === d.agentId)?.subAgentCount ?? 0) + 1
      : 1

  const setRoute = (idx: number, patch: Partial<EditRoute>) =>
    onChange({ routes: d.routes.map((r, i) => (i === idx ? { ...r, ...patch } : r)) })
  const removeRoute = (idx: number) =>
    onChange({ routes: d.routes.filter((_, i) => i !== idx) })
  const changeKind = (idx: number, kind: 'field' | 'default' | 'verdict') => {
    const base = d.routes[idx]
    if (kind === 'default') setRoute(idx, { isDefault: true, verdict: null, field: null, value: null })
    else if (kind === 'verdict') setRoute(idx, { isDefault: false, verdict: base.verdict ?? 'AJUSTAR', field: null, value: null })
    else setRoute(idx, { isDefault: false, verdict: null, field: base.field ?? '', operator: base.operator ?? 'Contains' })
  }

  return (
    <div className="wf-insp">
      <div className="wf-insp-title">Passo #{d.order}</div>

      {!isJoin && (
        <label className="wf-fld"><span>Agente</span>
          <PoSelect
            className="form-input"
            value={d.agentId}
            onChange={(e) => {
              const a = agents.find((x) => x.id === e.target.value)
              onChange({ agentId: e.target.value, agentName: a?.name ?? '', displayName: a ? (a.displayName || a.name) : '' })
            }}
          >
            <option value="">— escolha —</option>
            {agents.map((a) => <option key={a.id} value={a.id}>{a.displayName || a.name}</option>)}
          </PoSelect>
        </label>
      )}

      {!isJoin && node.data.agentId && (capabilities.skills.length > 0 || capabilities.tools.length > 0) && (
        <div className="wf-caps">
          <div className="wf-caps-title">O que este passo traz</div>
          {capabilities.skills.length > 0 && (
            <div className="wf-caps-row">
              <span>Habilidades</span>
              <div className="wf-chips">{capabilities.skills.map((s, i) => <span key={i} className="wf-chip skill">{s}</span>)}</div>
            </div>
          )}
          {capabilities.tools.length > 0 && (
            <div className="wf-caps-row">
              <span>Ferramentas</span>
              <div className="wf-chips">{capabilities.tools.map((t, i) => <span key={i} className="wf-chip tool">{t}</span>)}</div>
            </div>
          )}
        </div>
      )}

      <label className="wf-fld"><span>Tipo do passo</span>
        <PoSelect className="form-input" value={d.stepType} disabled title="O tipo e definido ao criar o passo. Para trocar, remova e adicione o bloco de novo.">
          <option value="Normal">Agente</option>
          <option value="GroupChat">Mesa Redonda</option>
          <option value="ConditionalRoute">Condição</option>
          <option value="Join">Convergência</option>
        </PoSelect>
        <small className="wf-fld-hint">Definido na criação. Para trocar, remova e adicione o bloco de novo.</small>
      </label>

      {isJoin && (
        <label className="wf-fld"><span>Política de convergência</span>
          <PoSelect className="form-input" value={d.joinPolicy ?? 'AllOf'} onChange={(e) => onChange({ joinPolicy: e.target.value as JoinPolicy })}>
            {JOIN_POLICIES.map((p) => <option key={p} value={p}>{p === 'AllOf' ? 'Espera todos os ramos' : 'Segue no primeiro ramo'}</option>)}
          </PoSelect>
        </label>
      )}

      {d.stepType === 'ConditionalRoute' && (
        <label className="wf-fld"><span>Campo de roteamento</span>
          <PoInput className="form-input" value={d.conditionalField ?? ''} placeholder="ex.: scope"
            onChange={(e) => onChange({ conditionalField: e.target.value || null })} />
        </label>
      )}

      <div className="wf-routes">
        <div className="wf-routes-head">
          <span>Rotas de saída</span>
        </div>
        {d.routes.length === 0 && (
          <div className="wf-routes-empty">
            Sem rotas. Arraste uma linha da alça de rota até outro passo para criar. Sem rota = segue pelo próximo por ordem.
          </div>
        )}
        {d.routes.map((r, i) => {
          const kind = r.isDefault ? 'default' : r.verdict ? 'verdict' : 'field'
          const targetLabel = stepOptions.find((o) => o.id === r.target)?.label ?? '(destino pela linha)'
          const allowed = knownFields.find((f) => f.name === r.field)?.allowedValues ?? []
          const usesValue = r.operator !== 'Exists' && r.operator !== 'NotExists'
          return (
            <div className="wf-route" key={i}>
              <div className="wf-route-row">
                <PoSelect className="form-input sm" value={kind} onChange={(e) => changeKind(i, e.target.value as 'field' | 'default' | 'verdict')}>
                  <option value="field">Campo</option>
                  <option value="verdict">Veredito</option>
                  <option value="default">Padrão</option>
                </PoSelect>
                <span className="wf-route-target" title="O destino é definido pela linha no canvas">
                  <i className="fa-solid fa-arrow-right-long"></i> {targetLabel}
                </span>
                <PoButton className="btn-mini ghost xs danger" onClick={() => removeRoute(i)} title="Remover rota"><i className="fa-solid fa-trash"></i></PoButton>
              </div>
              {kind === 'field' && (
                <div className="wf-route-row">
                  {knownFields.length > 0 ? (
                    <PoSelect className="form-input sm" value={r.field ?? ''} onChange={(e) => setRoute(i, { field: e.target.value, value: '' })}>
                      <option value="">— campo —</option>
                      {knownFields.map((f) => <option key={f.name} value={f.name}>{f.name}</option>)}
                    </PoSelect>
                  ) : (
                    <PoInput className="form-input sm" value={r.field ?? ''} placeholder="campo" onChange={(e) => setRoute(i, { field: e.target.value })} />
                  )}
                  <PoSelect className="form-input sm" value={r.operator} onChange={(e) => setRoute(i, { operator: e.target.value as RouteOperator })}>
                    {ROUTE_OPERATORS.map((op) => <option key={op} value={op}>{OPERATOR_LABEL[op]}</option>)}
                  </PoSelect>
                  {usesValue && (allowed.length > 0 ? (
                    <PoSelect className="form-input sm" value={r.value ?? ''} onChange={(e) => setRoute(i, { value: e.target.value })}>
                      <option value="">— valor —</option>
                      {allowed.map((v) => <option key={v} value={v}>{v}</option>)}
                    </PoSelect>
                  ) : (
                    <PoInput className="form-input sm" value={r.value ?? ''} placeholder="valor" onChange={(e) => setRoute(i, { value: e.target.value })} />
                  ))}
                </div>
              )}
              {kind === 'verdict' && (
                <div className="wf-route-row">
                  <PoSelect className="form-input sm" value={r.verdict ?? 'AJUSTAR'} onChange={(e) => setRoute(i, { verdict: e.target.value })}>
                    {STEP_VERDICTS.map((v) => <option key={v} value={v}>{v}</option>)}
                  </PoSelect>
                  <PoInput className="form-input sm" type="number" min={0} value={r.maxIterations} title="Máx. iterações (0 = teto padrão de 3 em rota AJUSTAR; sem teto nas demais)"
                    onChange={(e) => setRoute(i, { maxIterations: Math.max(0, Number(e.target.value) || 0) })} />
                </div>
              )}
            </div>
          )
        })}
      </div>

      {!isJoin && (
        <>
          <label className="wf-fld"><span>Timeout (min) — por invocação</span>
            <PoInput className="form-input" type="number" min={1} value={d.timeoutMinutes}
              onChange={(e) => onChange({ timeoutMinutes: Math.max(1, Number(e.target.value) || 1) })} />
          </label>
          <StepTimeoutHint stepType={d.stepType} timeoutMinutes={d.timeoutMinutes} invocations={invocations} />

          <label className="wf-fld"><span>Máx. tentativas (retry técnico)</span>
            <PoInput className="form-input" type="number" min={0} value={d.maxRetries}
              onChange={(e) => onChange({ maxRetries: Math.max(0, Number(e.target.value) || 0) })} />
          </label>

          <label className="wf-fld"><span>Artefato de saída</span>
            <PoInput className="form-input" value={d.outputArtifactPath ?? ''} placeholder="data/hr-peoplebudget/out/{Activity}/..."
              onChange={(e) => onChange({ outputArtifactPath: e.target.value || null })} />
          </label>

          <label className="wf-toggle">
            <PoCheckbox type="checkbox" checked={d.requiresApproval} onChange={(e) => onChange({ requiresApproval: e.target.checked })} />
            <span>Pede aprovação (gate) — pausa para um humano</span>
          </label>
        </>
      )}

      <PoButton className="btn-mini ghost danger u-mt-10" onClick={onDelete}>
        <i className="fa-solid fa-trash"></i> Remover passo
      </PoButton>
    </div>
  )
}

function StepTimeoutHint({
  stepType,
  timeoutMinutes,
  invocations,
}: {
  stepType: WorkflowStepType
  timeoutMinutes: number
  invocations: number
}) {
  const ceiling = (
    <>
      {' '}Quem corta de fato hoje é o teto global da rota (AgentFramework:ExecutionRoute:
      CliTimeoutMinutes); este campo registra a expectativa do passo.
    </>
  )

  if (stepType !== 'GroupChat') {
    return (
      <div className="wf-fld-hint">
        Vale por invocação da CLI, não pela etapa inteira.{ceiling}
      </div>
    )
  }

  return (
    <div className="wf-fld-hint">
      {invocations > 1 ? (
        <>
          A mesa redonda invoca a CLI {invocations}x ({invocations - 1} participantes + consolidação)
          e o limite vale para CADA uma: no pior caso, {invocations} × {timeoutMinutes} min ={' '}
          <b>{invocations * timeoutMinutes} min</b> de etapa.
        </>
      ) : (
        <>
          A mesa redonda invoca a CLI uma vez por participante mais uma de consolidação, e o limite
          vale para CADA uma. Escolha o agente facilitador para ver o pior caso desta etapa.
        </>
      )}
      {ceiling}
    </div>
  )
}
