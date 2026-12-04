import type {
  ExecutionPlannedStepDto,
  GraphStepPayload,
  JoinPolicy,
  RouteOperator,
  WorkflowStepDto,
  WorkflowStepRouteDto,
  WorkflowStepType,
} from '../../types/api'
import { JOIN_POLICIES, ROUTE_OPERATORS } from '../../types/api'

/** Aresta condicional de saida, editada no inspetor. `target` e o id do step
 * alvo. Substitui o lado do SUCESSO; a aresta de falha tecnica fica em
 * `nextStepIdOnFailure` do step. */
export interface EditRoute {
  field: string | null
  operator: RouteOperator
  value: string | null
  target: string
  isDefault: boolean
  /** Quando preenchido, casa por veredito (loop de qualidade), nao por campo. */
  verdict: string | null
  /** Teto de travessias numa rota de retorno; ao estourar, escala p/ gate. */
  maxIterations: number
}

export interface EditStep {
  id: string
  agentId: string
  agentName: string
  order: number
  stepType: WorkflowStepType
  requiresApproval: boolean
  timeoutMinutes: number
  maxRetries: number
  conditionalField: string | null
  outputArtifactPath: string | null
  /** Aresta de falha tecnica (excecao/timeout), ortogonal as rotas. */
  nextStepIdOnFailure: string | null
  /** Rotas n-arias de saida. Havendo rotas, elas decidem. */
  routes: EditRoute[]
  /** So em step Join. */
  joinPolicy: JoinPolicy | null
}

export const STEP_META: Record<WorkflowStepType, { label: string; color: string; short: string; icon: string }> = {
  Normal: { label: 'Agente', color: '#348fe2', short: 'A', icon: 'fa-robot' },
  GroupChat: { label: 'Mesa Redonda', color: '#8753de', short: 'MR', icon: 'fa-users' },
  ConditionalRoute: { label: 'Condição', color: '#f59c1a', short: '?', icon: 'fa-code-branch' },
  Join: { label: 'Convergência', color: '#49b6d6', short: '⋈', icon: 'fa-code-merge' },
}

export function normalizeStepType(v?: string | null): WorkflowStepType {
  if (v === 'GroupChat' || v === 'ConditionalRoute' || v === 'Join') return v
  return 'Normal'
}

function normalizeOperator(v?: string | null): RouteOperator {
  const match = ROUTE_OPERATORS.find((op) => op.toLowerCase() === (v ?? '').toLowerCase())
  return match ?? 'Equals'
}

function normalizeJoinPolicy(v?: string | null): JoinPolicy | null {
  const match = JOIN_POLICIES.find((p) => p.toLowerCase() === (v ?? '').toLowerCase())
  return match ?? null
}

/** ENTREGUE/AJUSTAR/BLOQUEADO e os nomes do enum caem num rotulo canonico. */
export function normalizeVerdict(v?: string | null): 'DELIVERED' | 'ADJUST' | 'BLOCKED' | null {
  switch ((v ?? '').trim().toUpperCase()) {
    case 'ENTREGUE':
    case 'DELIVERED':
      return 'DELIVERED'
    case 'AJUSTAR':
    case 'ADJUST':
      return 'ADJUST'
    case 'BLOQUEADO':
    case 'BLOCKED':
      return 'BLOCKED'
    default:
      return null
  }
}

/** Tipo da rota para a UI e para escolher a cor da aresta. */
export function routeKind(r: EditRoute): 'default' | 'verdict' | 'field' {
  if (r.isDefault) return 'default'
  if (r.verdict) return 'verdict'
  return 'field'
}

/** Traz o veredito para o vocabulario que o builder exibe (ENTREGUE/AJUSTAR/
 *  BLOQUEADO). O backend serializa o nome do enum (Delivered/Adjust/Blocked), que
 *  nao casa com as opcoes do combo; sem esta traducao a rota de veredito caia
 *  sempre em ENTREGUE (RIC-151, F-01). */
export function verdictToFrontier(v?: string | null): 'ENTREGUE' | 'AJUSTAR' | 'BLOQUEADO' | null {
  switch (normalizeVerdict(v)) {
    case 'DELIVERED': return 'ENTREGUE'
    case 'ADJUST': return 'AJUSTAR'
    case 'BLOCKED': return 'BLOQUEADO'
    default: return null
  }
}

function routeFromDto(r: WorkflowStepRouteDto): EditRoute {
  return {
    field: r.field ?? null,
    operator: normalizeOperator(r.operator),
    value: r.value ?? null,
    target: r.targetStepId,
    isDefault: r.isDefault ?? false,
    verdict: verdictToFrontier(r.verdict),
    maxIterations: r.maxIterations ?? 0,
  }
}

export function stepFromDto(s: WorkflowStepDto): EditStep {
  let routes = (s.routes ?? []).map(routeFromDto)

  // Conversao do formato antigo: uma aresta de sucesso legada vira uma rota
  // default apontando ao mesmo alvo — runtime-identico e uniformiza o builder.
  if (routes.length === 0 && s.nextStepIdOnSuccess) {
    routes = [
      {
        field: null,
        operator: 'Equals',
        value: null,
        target: s.nextStepIdOnSuccess,
        isDefault: true,
        verdict: null,
        maxIterations: 0,
      },
    ]
  }

  return {
    id: s.id,
    agentId: s.agentId,
    agentName: s.agentName,
    order: s.order,
    stepType: normalizeStepType(s.stepType),
    requiresApproval: s.requiresApproval,
    timeoutMinutes: s.timeoutMinutes,
    maxRetries: s.maxRetries ?? 0,
    conditionalField: s.conditionalField ?? null,
    outputArtifactPath: s.outputArtifactPath ?? null,
    nextStepIdOnFailure: s.nextStepIdOnFailure ?? null,
    routes,
    joinPolicy: normalizeJoinPolicy(s.joinPolicy),
  }
}

/** Converte um step do PLANO da execucao (snapshot, RIC-131) para o EditStep que
 * o grafo readonly consome. Reaproveita o mesmo modelo do builder. Sem StepId
 * (snapshot antigo), cai num id sintetico por ordem — o grafo degrada para
 * lista sem arestas. */
export function plannedToEditStep(p: ExecutionPlannedStepDto): EditStep {
  return {
    id: p.stepId ?? `order-${p.order}`,
    agentId: '',
    agentName: p.agentName,
    order: p.order,
    stepType: normalizeStepType(p.stepType),
    requiresApproval: p.requiresApproval,
    timeoutMinutes: 0,
    maxRetries: 0,
    conditionalField: p.conditionalField ?? null,
    outputArtifactPath: null,
    nextStepIdOnFailure: p.nextStepIdOnFailure ?? null,
    routes: (p.routes ?? []).map((r) => ({
      field: r.field ?? null,
      operator: normalizeOperator(r.operator),
      value: r.value ?? null,
      target: r.targetStepId,
      isDefault: r.isDefault ?? false,
      verdict: verdictToFrontier(r.verdict),
      maxIterations: r.maxIterations ?? 0,
    })),
    joinPolicy: normalizeJoinPolicy(p.joinPolicy),
  }
}

function routeToDto(r: EditRoute): WorkflowStepRouteDto {
  return {
    field: r.field || null,
    operator: r.operator,
    value: r.value || null,
    targetStepId: r.target,
    isDefault: r.isDefault,
    verdict: r.verdict || null,
    maxIterations: r.maxIterations || 0,
  }
}

export function toGraphPayload(steps: EditStep[]): GraphStepPayload[] {
  return steps.map((s) => ({
    id: s.id,
    agentId: s.agentId,
    agentName: s.agentName || null,
    order: s.order,
    stepType: s.stepType,
    requiresApproval: s.requiresApproval,
    timeoutMinutes: s.timeoutMinutes,
    maxRetries: s.maxRetries,
    conditionalField: s.conditionalField || null,
    outputArtifactPath: s.outputArtifactPath || null,
    // Havendo rotas, elas decidem o lado do sucesso; nao emitimos aresta legada.
    nextStepIdOnSuccess: null,
    nextStepIdOnFailure: s.nextStepIdOnFailure || null,
    routes: s.routes.map(routeToDto),
    joinPolicy: s.stepType === 'Join' ? s.joinPolicy ?? 'AllOf' : null,
  }))
}

/** Operadores que comparam contra um valor (os demais so olham presenca). */
function operatorComparesValue(op: RouteOperator): boolean {
  return op !== 'Exists' && op !== 'NotExists'
}

/** Conta arestas de ENTRADA de cada step (falha + alvos de rota) — base da
 * regra do Join. */
function inboundDegree(steps: EditStep[]): Map<string, number> {
  const degree = new Map<string, number>()
  const bump = (id: string | null) => {
    if (!id) return
    degree.set(id, (degree.get(id) ?? 0) + 1)
  }
  for (const s of steps) {
    bump(s.nextStepIdOnFailure)
    for (const r of s.routes) bump(r.target)
  }
  return degree
}

/** Erros de validacao do grafo, no total e por step. Espelha o
 * SaveWorkflowGraphCommandValidator + as regras de ReplaceGraph do backend. */
export function validateGraph(steps: EditStep[]): { errors: string[]; byStep: Record<string, string[]> } {
  const errors: string[] = []
  const byStep: Record<string, string[]> = {}
  const push = (id: string, msg: string) => {
    (byStep[id] ??= []).push(msg)
  }

  if (steps.length === 0) {
    errors.push('O grafo precisa de ao menos um passo.')
    return { errors, byStep }
  }

  const ids = new Set(steps.map((s) => s.id))
  const orders = new Set<number>()
  const degree = inboundDegree(steps)

  for (const s of steps) {
    if (!s.agentId && s.stepType !== 'Join') push(s.id, 'Escolha um agente para este passo.')
    if (orders.has(s.order)) errors.push('Ha passos com a mesma ordem.')
    orders.add(s.order)

    if (s.stepType === 'ConditionalRoute' && !s.conditionalField?.trim())
      push(s.id, 'Passo de condição exige um campo de roteamento.')

    if (s.nextStepIdOnFailure && !ids.has(s.nextStepIdOnFailure))
      push(s.id, 'Aresta de falha aponta para um passo inexistente.')

    if (s.stepType === 'ConditionalRoute' && s.routes.length === 0)
      push(s.id, 'Passo de condição exige ao menos uma rota.')

    if (s.stepType === 'Join' && (degree.get(s.id) ?? 0) < 2)
      push(s.id, 'Convergência (Join) precisa de ao menos duas arestas de entrada.')

    if (s.routes.filter((r) => r.isDefault).length > 1)
      push(s.id, 'Passo tem mais de uma rota padrão.')

    for (const r of s.routes) {
      if (!r.target || !ids.has(r.target)) {
        push(s.id, 'Rota aponta para um passo inexistente.')
        continue
      }
      if (r.isDefault) continue
      const isVerdict = !!r.verdict
      if (!isVerdict && !r.field?.trim())
        push(s.id, 'Rota não-padrão exige um campo ou um veredito.')
      if (isVerdict && !normalizeVerdict(r.verdict))
        push(s.id, 'Veredito de rota inválido (ENTREGUE | AJUSTAR | BLOQUEADO).')
      if (!isVerdict && operatorComparesValue(r.operator) && !r.value?.trim())
        push(s.id, 'Rota com operador de comparação exige um valor.')
      if (r.maxIterations < 0)
        push(s.id, 'MaxIterations da rota não pode ser negativo.')
    }
  }

  for (const list of Object.values(byStep)) errors.push(...list)
  return { errors: [...new Set(errors)], byStep }
}

function lookupField(fields: Record<string, string[]>, field: string): string[] {
  for (const [key, values] of Object.entries(fields)) {
    if (key.toLowerCase() === field.toLowerCase()) return values
  }
  return []
}

const eq = (a: string, b: string) => a.toLowerCase() === b.toLowerCase()

/** Avalia uma rota contra os campos simulados e o veredito simulado. Espelha
 * WorkflowStepRoute.Matches do backend. */
export function routeMatches(r: EditRoute, fields: Record<string, string[]>, verdict: string | null): boolean {
  if (r.isDefault) return false
  if (r.verdict) return normalizeVerdict(verdict) !== null && normalizeVerdict(verdict) === normalizeVerdict(r.verdict)
  if (!r.field?.trim()) return false

  const values = lookupField(fields, r.field)
  switch (r.operator) {
    case 'Exists':
      return values.length > 0
    case 'NotExists':
      return values.length === 0
    case 'Contains':
      return r.value != null && values.some((v) => eq(v, r.value!))
    case 'NotContains':
      return r.value != null && !values.some((v) => eq(v, r.value!))
    case 'Equals':
      return r.value != null && values.length === 1 && eq(values[0], r.value)
    case 'NotEquals':
      return !(r.value != null && values.length === 1 && eq(values[0], r.value))
    default:
      return false
  }
}

/** Posicao de um no no canvas do fluxograma. */
export interface FlowPoint {
  x: number
  y: number
}

export interface FlowLayout {
  /** Posicao de cada step, por id. */
  positions: Map<string, FlowPoint>
  /** Step de entrada (menor ordem); null quando o grafo esta vazio. */
  entryId: string | null
  /** Steps sem sucessor a frente — ligam ao terminal de fim. */
  endIds: string[]
  /** Ancoras dos terminais sinteticos Inicio e Fim. */
  start: FlowPoint
  end: FlowPoint
}

const FLOW_COL_W = 250
const FLOW_ROW_H = 128

/**
 * Sucessores "para frente" de um step, na mesma regra que o traceGraph usa para
 * caminhar: alvos das rotas, a aresta de falha e — quando o step nao tem rota
 * nenhuma — o proximo por ordem.
 */
function successorsOf(step: EditStep, ordered: EditStep[], byId: Map<string, EditStep>): string[] {
  const targets = new Set<string>()
  for (const r of step.routes) {
    if (r.target && byId.has(r.target)) targets.add(r.target)
  }
  if (step.nextStepIdOnFailure && byId.has(step.nextStepIdOnFailure)) targets.add(step.nextStepIdOnFailure)
  if (step.routes.length === 0) {
    const next = ordered.find((o) => o.order > step.order)
    if (next) targets.add(next.id)
  }
  return [...targets]
}

/**
 * Posiciona o grafo como fluxograma: uma coluna por profundidade (caminho mais
 * longo a partir da entrada, ignorando arestas de retorno) e os passos da mesma
 * coluna empilhados e centrados verticalmente. Sem dependencia de React Flow —
 * devolve so coordenadas, para servir a qualquer canvas.
 */
export function layoutFlowchart(steps: EditStep[]): FlowLayout {
  const empty: FlowLayout = { positions: new Map(), entryId: null, endIds: [], start: { x: 0, y: 0 }, end: { x: 0, y: 0 } }
  if (steps.length === 0) return empty

  const ordered = [...steps].sort((a, b) => a.order - b.order)
  const byId = new Map(ordered.map((s) => [s.id, s]))

  const successors = new Map<string, string[]>()
  for (const s of ordered) successors.set(s.id, successorsOf(s, ordered, byId))

  // Percorrer em ordem crescente basta: so aresta para ordem MAIOR empurra
  // coluna, entao a coluna de um step ja esta fechada quando ele e visitado.
  const column = new Map<string, number>(ordered.map((s) => [s.id, 0]))
  for (const s of ordered) {
    const base = column.get(s.id) ?? 0
    for (const targetId of successors.get(s.id) ?? []) {
      const target = byId.get(targetId)
      if (!target || target.order <= s.order) continue
      column.set(targetId, Math.max(column.get(targetId) ?? 0, base + 1))
    }
  }

  const byColumn = new Map<number, string[]>()
  for (const s of ordered) {
    const col = column.get(s.id) ?? 0
    const bucket = byColumn.get(col)
    if (bucket) bucket.push(s.id)
    else byColumn.set(col, [s.id])
  }

  const positions = new Map<string, FlowPoint>()
  for (const [col, ids] of byColumn) {
    ids.forEach((id, i) => {
      positions.set(id, { x: col * FLOW_COL_W, y: (i - (ids.length - 1) / 2) * FLOW_ROW_H })
    })
  }

  const entryId = ordered[0].id
  const endIds = ordered
    .filter((s) => (successors.get(s.id) ?? []).every((t) => (byId.get(t)?.order ?? 0) <= s.order))
    .map((s) => s.id)

  const lastColumn = Math.max(...column.values())
  const endYs = endIds.map((id) => positions.get(id)?.y ?? 0)
  const endY = endYs.length > 0 ? endYs.reduce((a, b) => a + b, 0) / endYs.length : 0

  return {
    positions,
    entryId,
    endIds,
    start: { x: -FLOW_COL_W, y: positions.get(entryId)?.y ?? 0 },
    end: { x: (lastColumn + 1) * FLOW_COL_W, y: endY },
  }
}

export interface TraceItem {
  stepId: string
  agentName: string
  stepType: WorkflowStepType
  requiresApproval: boolean
  conditionalField: string | null
  note: string
  /** Rotas que disparariam (alvo por nome) e ramos pulados, para exibicao. */
  routeNote: string | null
}

/**
 * Dry-run: percorre o grafo usando os campos simulados. Em cada bifurcacao
 * mostra a rota tomada e os ramos pulados. Segue a PRIMEIRA rota que casa (ou a
 * default, ou o proximo por order). Detecta ciclo sem saida contando travessias
 * por aresta.
 */
export function traceGraph(steps: EditStep[], simulatedFields: Record<string, string[]> = {}): TraceItem[] {
  if (steps.length === 0) return []
  const ordered = [...steps].sort((a, b) => a.order - b.order)
  const byId = new Map(ordered.map((s) => [s.id, s]))
  const nameOf = (id: string) => byId.get(id)?.agentName || byId.get(id)?.stepType || id.slice(0, 6)
  const verdict = (lookupField(simulatedFields, 'verdict')[0] ?? null)

  const trace: TraceItem[] = []
  const edgeCount = new Map<string, number>()

  let current: EditStep | undefined = ordered[0]
  let guard = 0
  while (current && guard < ordered.length * 4 + 5) {
    guard++

    const note = current.requiresApproval
      ? 'pausaria para sua aprovação (gate)'
      : current.stepType === 'Join'
        ? `converge (${current.joinPolicy ?? 'AllOf'})`
        : current.stepType === 'ConditionalRoute'
          ? 'nó de decisão (não executa agente)'
          : current.stepType === 'GroupChat'
            ? 'discussão multi-agente'
            : 'executa o agente'

    // Escolhe a proxima aresta a seguir.
    const conditional: EditRoute[] = current.routes.filter((r) => !r.isDefault)
    const matched: EditRoute[] = conditional.filter((r) => routeMatches(r, simulatedFields, verdict))
    const def: EditRoute | undefined = current.routes.find((r) => r.isDefault)

    let routeNote: string | null = null
    let nextId: string | null = null

    if (current.routes.length > 0) {
      if (matched.length > 0) {
        nextId = matched[0].target
        const takenTargets = new Set(matched.map((r) => r.target))
        const taken = matched.map((r) => nameOf(r.target)).join(', ')
        const skipped = conditional.filter((r) => !takenTargets.has(r.target)).map((r) => nameOf(r.target))
        routeNote = `→ ${taken}${skipped.length ? ` · pula ${skipped.join(', ')}` : ''}`
      } else if (def) {
        nextId = def.target
        routeNote = `→ ${nameOf(def.target)} (rota padrão)`
      } else {
        routeNote = 'nenhuma rota casou; cai no próximo por ordem'
      }
    }

    trace.push({
      stepId: current.id,
      agentName: current.agentName || `(${STEP_META[current.stepType].label})`,
      stepType: current.stepType,
      requiresApproval: current.requiresApproval,
      conditionalField: current.conditionalField,
      note,
      routeNote,
    })

    const nextStep: EditStep | undefined = nextId
      ? byId.get(nextId)
      : ordered.find((s) => s.order > current!.order)

    if (!nextStep) break

    const edgeKey = `${current.id}->${nextStep.id}`
    const seen = (edgeCount.get(edgeKey) ?? 0) + 1
    edgeCount.set(edgeKey, seen)
    if (seen > 3) {
      trace.push({
        stepId: nextStep.id,
        agentName: nextStep.agentName || `(${STEP_META[nextStep.stepType].label})`,
        stepType: nextStep.stepType,
        requiresApproval: nextStep.requiresApproval,
        conditionalField: nextStep.conditionalField,
        note: 'ciclo sem saída detectado — a execução seria barrada pela guarda de iterações',
        routeNote: null,
      })
      break
    }

    current = nextStep
  }
  return trace
}
