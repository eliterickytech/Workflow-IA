import { PoTabs, PoButton, PoInput } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { Background, Controls, MarkerType, ReactFlow, type Edge } from '@xyflow/react'
import '@xyflow/react/dist/style.css'
import { useTweaks } from '../../hooks/useTweaks'
import { StepNode, type StepNodeType } from './StepNode'
import { TerminalNode, type TerminalNodeType } from './TerminalNode'
import { STEP_META, layoutFlowchart, routeKind, traceGraph, type EditStep } from './workflowGraph'

const nodeTypes = { step: StepNode, terminal: TerminalNode }

const START_ID = '__flow-start'
const END_ID = '__flow-end'

/**
 * Parseia a entrada de campos simulados: `scope=backend,frontend; verdict=AJUSTAR`
 * vira { scope: ['backend','frontend'], verdict: ['AJUSTAR'] }.
 */
function parseSimulatedFields(raw: string): Record<string, string[]> {
  const out: Record<string, string[]> = {}
  for (const part of raw.split(/[;\n]+/)) {
    const eq = part.indexOf('=')
    if (eq < 0) continue
    const key = part.slice(0, eq).trim()
    if (!key) continue
    out[key] = part.slice(eq + 1).split(',').map((v) => v.trim()).filter(Boolean)
  }
  return out
}

type Mode = 'detalhado' | 'fluxograma'

/**
 * Modal de pre-visualizacao com dois modos (RIC-151, F-04): DETALHADO (dry-run
 * que percorre o grafo com campos simulados e mostra a rota tomada em cada
 * bifurcacao) e FLUXOGRAMA (o grafo desenhado, so leitura). Sem efeito nenhum.
 */
export function WorkflowPreviewModal({
  name,
  steps,
  onClose,
}: {
  name: string
  steps: EditStep[]
  onClose: () => void
}) {
  const [mode, setMode] = useState<Mode>('detalhado')
  const [fieldsRaw, setFieldsRaw] = useState('')
  const simulated = useMemo(() => parseSimulatedFields(fieldsRaw), [fieldsRaw])
  const trace = useMemo(() => traceGraph(steps, simulated), [steps, simulated])
  const { tweaks } = useTweaks()

  const ordered = useMemo(() => [...steps].sort((a, b) => a.order - b.order), [steps])

  const layout = useMemo(() => layoutFlowchart(ordered), [ordered])

  const flowNodes: (StepNodeType | TerminalNodeType)[] = useMemo(() => {
    const min = ordered[0]?.order
    if (ordered.length === 0) return []

    const stepNodes: StepNodeType[] = ordered.map((s) => ({
      id: s.id,
      type: 'step',
      position: layout.positions.get(s.id) ?? { x: 0, y: 0 },
      data: {
        agentId: s.agentId,
        agentName: s.agentName,
        displayName: s.agentName,
        order: s.order,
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
      },
    }))

    const terminals: TerminalNodeType[] = [
      { id: START_ID, type: 'terminal', position: layout.start, data: { kind: 'start', label: 'Início' }, draggable: false, selectable: false },
      { id: END_ID, type: 'terminal', position: layout.end, data: { kind: 'end', label: 'Fim' }, draggable: false, selectable: false },
    ]
    return [...terminals, ...stepNodes]
  }, [ordered, layout])

  const flowEdges: Edge[] = useMemo(() => {
    const orderOf = new Map(ordered.map((s) => [s.id, s.order]))
    const out: Edge[] = []
    if (layout.entryId) {
      out.push({
        id: 'e-start',
        source: START_ID,
        sourceHandle: 'route',
        target: layout.entryId,
        style: { strokeWidth: 1.6 },
        markerEnd: { type: MarkerType.ArrowClosed },
      })
    }
    for (const endId of layout.endIds) {
      out.push({
        id: `e-end-${endId}`,
        source: endId,
        sourceHandle: 'route',
        target: END_ID,
        style: { strokeWidth: 1.6 },
        markerEnd: { type: MarkerType.ArrowClosed },
      })
    }
    for (const s of ordered) {
      s.routes.forEach((r, i) => {
        if (!r.target) return
        const kind = routeKind(r)
        const isLoop = (orderOf.get(r.target) ?? 0) < s.order
        const base = kind === 'default' ? 'padrão' : kind === 'verdict' ? (r.verdict ?? 'veredito') : (r.field ?? 'campo')
        out.push({
          id: `r-${s.id}-${i}`,
          source: s.id,
          sourceHandle: 'route',
          target: r.target,
          label: isLoop ? `↩ ${base}` : base,
          animated: isLoop,
          style: { strokeWidth: 1.6, strokeDasharray: isLoop ? '6 4' : undefined },
          markerEnd: { type: MarkerType.ArrowClosed },
        })
      })
      // Sem rota declarada o motor cai no proximo por ordem; o fluxograma mostra
      // essa sequencia implicita para nunca ficar um passo solto no canvas.
      if (s.routes.length === 0) {
        const next = ordered.find((o) => o.order > s.order)
        if (next) {
          out.push({
            id: `s-${s.id}`,
            source: s.id,
            sourceHandle: 'route',
            target: next.id,
            label: 'sequência',
            labelStyle: { opacity: 0.7 },
            style: { strokeWidth: 1.4, strokeDasharray: '3 4' },
            markerEnd: { type: MarkerType.ArrowClosed },
          })
        }
      }
      if (s.nextStepIdOnFailure) {
        out.push({
          id: `f-${s.id}`,
          source: s.id,
          sourceHandle: 'failure',
          target: s.nextStepIdOnFailure,
          label: 'falha',
          style: { stroke: '#ff5b57', strokeWidth: 1.6 },
          markerEnd: { type: MarkerType.ArrowClosed, color: '#ff5b57' },
        })
      }
    }
    return out
  }, [ordered, layout])

  return (
    <div className="modal-scrim" onClick={onClose}>
      <div className={`modal wf-preview ${mode === 'fluxograma' ? 'w-900' : 'w-480'}`} onClick={(e) => e.stopPropagation()}>
        <div className="modal-head stacked">
          <div className="mh-line">
            <div className="mh-title">
              <h2 className="page-h1 u-m-0 u-fs-15" title={name}>{name}</h2>
              <span className="wf-stamp" title="Simulação: nada é executado nem salvo">Pré-visualização</span>
            </div>
            <PoButton type="button" className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
          </div>
          <PoTabs className="wf-mode-toggle" role="tablist">
            <PoButton role="tab" aria-selected={mode === 'detalhado'} className={mode === 'detalhado' ? 'on' : ''} onClick={() => setMode('detalhado')}>
              <i className="fa-solid fa-list-check"></i> Detalhado
            </PoButton>
            <PoButton role="tab" aria-selected={mode === 'fluxograma'} className={mode === 'fluxograma' ? 'on' : ''} onClick={() => setMode('fluxograma')}>
              <i className="fa-solid fa-diagram-project"></i> Fluxograma
            </PoButton>
          </PoTabs>
        </div>

        <div className={`modal-body${mode === 'fluxograma' ? ' wf-flow-body' : ''}`}>
          {mode === 'detalhado' ? (
            <>
              <label className="wf-fld"><span>Campos simulados (opcional)</span>
                <PoInput
                  className="form-input"
                  value={fieldsRaw}
                  placeholder="scope=backend,frontend; verdict=AJUSTAR"
                  onChange={(e) => setFieldsRaw(e.target.value)}
                />
              </label>
              <small className="muted u-block u-mb-10">
                Preencha os campos que os agentes emitiriam para ver por qual rota o fluxo desviaria.
              </small>

              <div className="wf-tl">
                {trace.length === 0 && <div className="u-empty-cell">Nada para simular — adicione passos ao grafo.</div>}
                {trace.map((t, i) => {
                  const meta = STEP_META[t.stepType]
                  const color = t.requiresApproval ? 'var(--st-retry, #f59c1a)' : meta.color
                  return (
                    <div className="wf-tl-item" key={`${t.stepId}-${i}`}>
                      <span className="wf-tl-dot" style={{ background: color }}>
                        <i className={`fa-solid ${t.requiresApproval ? 'fa-lock' : meta.icon}`}></i>
                      </span>
                      <div className="wf-tl-body">
                        <b>{t.agentName}</b>
                        <small>{meta.label} — {t.note}</small>
                        {t.routeNote && <small className="wf-tl-route">{t.routeNote}</small>}
                      </div>
                    </div>
                  )
                })}
                {trace.length > 0 && (
                  <div className="wf-tl-item">
                    <span className="wf-tl-dot" style={{ background: 'var(--st-done, #00acac)' }}><i className="fa-solid fa-flag-checkered"></i></span>
                    <div className="wf-tl-body"><b>Fim</b><small>o fluxo termina aqui</small></div>
                  </div>
                )}
              </div>
            </>
          ) : flowNodes.length === 0 ? (
            <div className="u-empty-cell">Nada para desenhar — adicione passos ao grafo.</div>
          ) : (
            <>
              <div className="wf-preview-canvas">
                <ReactFlow
                  nodes={flowNodes}
                  edges={flowEdges}
                  nodeTypes={nodeTypes}
                  colorMode={tweaks.dark ? 'dark' : 'light'}
                  nodesConnectable={false}
                  nodesDraggable={false}
                  elementsSelectable={false}
                  fitView
                  proOptions={{ hideAttribution: true }}
                >
                  <Background gap={16} color="var(--wf-dot, #d9e2e7)" />
                  <Controls showInteractive={false} />
                </ReactFlow>
              </div>
              <div className="wf-legend">
                <span><i className="wf-lg route"></i> rota condicional / padrão</span>
                <span><i className="wf-lg seq"></i> sequência (sem rota declarada)</span>
                <span><i className="wf-lg loop"></i> retorno (loop)</span>
                <span><i className="wf-lg fail"></i> falha técnica</span>
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  )
}
