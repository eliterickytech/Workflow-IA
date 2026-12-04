import { PoDialog } from '../../components/po/Dialog'
import { PoButton, PoCheckbox, PoSelect } from '../../components/po/Controls'
import { createContext, useContext, useState } from 'react'
import { areStepRunsComplete, createStepSequence } from './stepSequence'
import { StatusBadge } from '../../components/widgets/Widgets'
import { useSubProjects } from '../../hooks/useActivities'
import { useSetStepRunSubProject } from '../../hooks/useExecutions'
import { apiErrorMessage } from '../../lib/api'
import { useToast } from '../../components/feedback/Feedback'
import { stepTokens, totalTokens as describeTotalTokens } from '../../lib/tokens'
import { TokensValue } from '../../components/widgets/TokensValue'
import { StageChecklistPanel } from './StageChecklistPanel'
import { GateTimelinePanel } from '../Activities/GateTimelinePanel'
import type { ExecutionChecklistDto, ExecutionPlannedStepDto, ExecutionStepDto, ExecutionStepRunDto, ExecutionStatus } from '../../types/api'

const TimelineContext = createContext<{
  sequence: ReturnType<typeof createStepSequence>
  failureReason?: string | null
  failedRunId?: string
  checklist?: ExecutionChecklistDto | null
  terminal?: boolean
  selectedSubProject?: string | null
  activityId?: string
  executionId?: string
} | null>(null)

function StageChecklist({ order }: { order: number }) {
  const context = useContext(TimelineContext)
  const stages = context?.checklist?.stages?.filter(stage => stage.stepOrder === order) ?? []
  return <>{stages.map(stage => <StageChecklistPanel key={`${order}:${stage.agentName}`} stage={stage}
    developmentItems={stage.developmentItems ?? ((context?.checklist?.stagePolicyVersion ?? 0) < 2 && stage.agentName === 'ExpertDeveloper' ? context?.checklist?.items.filter(item =>
      item.kind === 'Criterion') : [])}
    planApproval={['ExpertDeveloper', 'FrontendSpecialist'].includes(stage.agentName) && context?.activityId
      ? <GateTimelinePanel activityId={context.activityId} executionId={context.executionId} planOnlyStepOrder={order} embedded /> : undefined} />)}</>
}

function StageNumber({ order, className, compact = false }: { order: number; className?: string; compact?: boolean }) {
  const context = useContext(TimelineContext)
  return <span className={className} title={`Identificador no histórico: ${order}`} style={compact ? undefined : { minWidth: 'max-content', paddingInline: 6 }}>
    {context ? compact ? context.sequence.position(order) : context.sequence.label(order) : order}
  </span>
}

function StepFailure({ step }: { step: ExecutionStepRunDto }) {
  const context = useContext(TimelineContext)
  const reason = step.id === context?.failedRunId ? context.failureReason : null
  return reason ? <div role="alert" className="modal-warn"><b>Motivo da falha</b><pre style={{ whiteSpace: 'pre-wrap' }}>{reason}</pre></div> : null
}

/** Descrição da macro-etapa inteira (mostrada logo abaixo do cabeçalho da seção). */
function macroDescription(workflowName: string | undefined, macro: number): string {
  if (workflowName === 'sdd-simple') {
    switch (macro) {
      case 1: return '6 agentes debatem em rounds até consenso unânime. Produz IMPACTO + PROJETOS.'
      case 2: return 'Escrita colaborativa dos 4 documentos SDD (spec, plan, tasks, progress).'
      case 3: return 'O Arquiteto de Sistemas cria a branch {ISSUE} nos repositórios afetados.'
      case 4: return 'Os desenvolvedores implementam o código. Cada subprojeto vira uma subetapa (4.1, 4.2, …).'
      case 5: return 'O Product Owner Final avalia e emite o veredito + ata no Jira.'
    }
  }
  if (workflowName === 'middle') {
    switch (macro) {
      case 3: return 'O Arquiteto aprova a arquitetura (3) e em seguida cria a branch (3.5).'
      case 4: return 'Implementação roteada por contexto (Backend/Frontend).'
    }
  }
  return ''
}

const AGENT_COLORS: Record<string, string> = {
  expert_developer: '#348fe2',
  frontend_specialist: '#fb5597',
  systems_architect: '#8753de',
  product_owner: '#00acac',
  product_owner_final: '#0c9abe',
  requirements_analyst: '#90ca4b',
  roundtable_facilitator: '#f59c1a',
}
const agentColor = (id: string) => {
  const key = Object.keys(AGENT_COLORS).find((k) => id.includes(k))
  return key ? AGENT_COLORS[key] : '#727cb6'
}
const agentShort = (id: string) => {
  if (id.includes('expert_developer')) return 'EX'
  if (id.includes('frontend')) return 'FE'
  if (id.includes('systems_arch')) return 'AR'
  if (id.includes('product_owner_final')) return 'PF'
  if (id.includes('product_owner')) return 'PO'
  if (id.includes('requirements')) return 'RA'
  if (id.includes('roundtable')) return 'RT'
  return id.slice(0, 2).toUpperCase()
}

const fmtDur = (s: number | null | undefined) => {
  if (!s) return '—'
  return s >= 60 ? Math.floor(s / 60) + 'm ' + (s % 60) + 's' : s + 's'
}
const clock = (iso: string | null | undefined) => {
  if (!iso) return '—'
  return new Date(iso).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

const stepStatus = (s: ExecutionStepRunDto): ExecutionStatus => {
  if (s.isSkipped) return 'Pending'
  if (s.failed) return 'Failed'
  if (s.endedAt) return 'Completed'
  if (!s.startedAt) return 'Pending'
  return 'Running'
}

function StepCompletion({ steps, label }: { steps: ExecutionStepRunDto[]; label: string }) {
  const completed = areStepRunsComplete(steps)
  return <PoCheckbox checked={completed} readOnly disabled aria-label={`${label}: execução concluída`}
    title="Indica o encerramento da chamada. O aceite da entrega depende do checklist obrigatório." />
}

interface StepModalProps {
  step: ExecutionStepRunDto | null
  onClose: () => void
}

function StepModal({ step, onClose }: StepModalProps) {
  if (!step) return null
  const status = stepStatus(step)
  const color = agentColor(step.agentName)
  return (
    <div className="modal-scrim">
      <PoDialog className="modal">
        <div className="modal-head">
          <div>
            <StageNumber className="tl-order" order={step.stepOrder} />
            <b className="u-ml-8">{step.agentName}</b>
          </div>
          <PoButton className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>
        <div className="modal-body">
          <StepFailure step={step} />
          <div className="modal-grid">
            <div>
              <small>Agente</small>
              <b>
                <span className="ms-av" style={{ background: color }}>{agentShort(step.agentName)}</span>
                {' '}{step.agentName}
              </b>
            </div>
            <div><small>Situação</small><b className='muted'><StatusBadge status={status} /></b></div>
            <div><small>Duração</small><b className='muted'>{fmtDur(step.durationSeconds)}</b></div>
            <div><small>Retentativas</small><b className={step.retries ? 'u-t-retry' : 'muted'}>{step.retries}</b></div>
            <div><small>Tokens</small><b className='muted'><TokensValue value={stepTokens(step, (v) => v.toLocaleString('pt-BR'))} /></b></div>
            <div><small>Início</small><b className='muted'>{clock(step.startedAt)}</b></div>
            <div><small>Fim</small><b className='muted'>{clock(step.endedAt)}</b></div>
          </div>
          {step.lastRetryReason && (
            <div className="modal-warn">
              <i className="fa-solid fa-triangle-exclamation"></i> {step.lastRetryReason}
            </div>
          )}
          {step.outputSummary && (
            <>
              <div className="modal-section-label">Resumo da saída</div>
              <div className="modal-output">{step.outputSummary}</div>
            </>
          )}
          <div className="modal-section-label">Identificador no histórico</div>
          <div className="muted u-fs-12">{step.stepOrder}</div>
        </div>
        <div className="modal-foot">
          <PoButton className="btn-mini ghost" disabled title="Em breve">
            <i className="fa-solid fa-rotate-right"></i> Reexecutar etapa
          </PoButton>
          <PoButton className="btn-mini brand" onClick={onClose}>Fechar</PoButton>
        </div>
      </PoDialog>
    </div>
  )
}

interface StepNodeProps {
  s: ExecutionStepRunDto
  onOpen: (s: ExecutionStepRunDto) => void
}

function StepNode({ s, onOpen }: StepNodeProps) {
  const status = stepStatus(s)
  const color = agentColor(s.agentName)
  const cls = ['tl-step', `st-${status.toLowerCase()}`]
  if (s.retries > 0) cls.push('has-retry')

  return (
    <div className={cls.join(' ')}>
      <div className="tl-marker" style={{ '--mc': color } as React.CSSProperties}>
        {status === 'Completed' && <i className="fa-solid fa-check"></i>}
        {status === 'Running' && <i className="fa-solid fa-circle-notch fa-spin"></i>}
        {status === 'Failed' && <i className="fa-solid fa-xmark"></i>}
        {status === 'Pending' && <i className="fa-solid fa-clock"></i>}
      </div>
      <div className="tl-card" onClick={() => onOpen(s)}>
        <div className="tl-card-top">
          <StepCompletion steps={[s]} label={s.agentName} />
          <StageNumber className="tl-order" order={s.stepOrder} />
          <span className="tl-agent" style={{ '--ac': color } as React.CSSProperties}>
            <span className="tl-ag-av">{agentShort(s.agentName)}</span>
            {s.agentName}
          </span>
          {s.retries > 0 && (
            <span className="tl-retry">
              <i className="fa-solid fa-rotate"></i> {s.retries} retentativa{s.retries > 1 ? 's' : ''}
            </span>
          )}
          <span className="tl-spacer"></span>
          <span className="tl-dur"><i className="fa-regular fa-clock"></i> {fmtDur(s.durationSeconds)}</span>
        </div>
        <StepFailure step={s} />
        <StageChecklist order={s.stepOrder} />
        {s.outputSummary && <div className="tl-summary">{s.outputSummary}</div>}
        <div className="tl-meta">
          <span title="Início → fim">
            <i className="fa-solid fa-play"></i> {clock(s.startedAt)} → {clock(s.endedAt)}
          </span>
          <span><i className="fa-solid fa-coins"></i> <TokensValue value={stepTokens(s)} />{!s.tokensNotMeasured && ' tokens'}</span>
          {s.lastRetryReason && (
            <PoButton className="tl-reason" onClick={(e) => { e.stopPropagation(); onOpen(s) }}>
              <i className="fa-solid fa-circle-info"></i> ver motivo
            </PoButton>
          )}
          <PoButton className="tl-replay" disabled title="Reexecutar etapa (em breve)">
            <i className="fa-solid fa-rotate-right"></i> Reexecutar
          </PoButton>
        </div>
      </div>
    </div>
  )
}

// Rótulos das macro-etapas por workflow. O número é Math.floor(stepOrder).
// O "3.5" do middle/sdd-simple cai na macro 3 (criação de branch); identificamos
// pela ausência de 3.0 no fluxo (heurística simples — se houver múltiplas
// subetapas na macro 3 com rótulo diferente, basta estender o mapeamento).
const MACRO_LABELS: Record<string, Record<number, string>> = {
  basic: {
    1: 'Product Owner',
    2: 'Analista de Requisitos',
    3: 'Arquiteto de Sistemas',
    4: 'Implementação',
    5: 'Product Owner Final',
  },
  middle: {
    1: 'Product Owner',
    2: 'Analista de Requisitos',
    3: 'Arquiteto de Sistemas (+ Criação de branch 3.5)',
    4: 'Implementação',
    5: 'Product Owner Final',
  },
  'sdd-simple': {
    1: 'Mesa Redonda',
    2: 'Escrita do SDD',
    3: 'Criação de branches',
    4: 'Implementação',
    5: 'Product Owner Final',
  },
}

const macroLabel = (workflowName: string | undefined, macro: number, plannedLabels?: Map<number, string>): string => {
  const map = (workflowName && MACRO_LABELS[workflowName]) || {}
  return plannedLabels?.get(macro) ?? map[macro] ?? `Etapa ${macro}`
}

interface MacroSectionProps {
  macro: number
  label: string
  description?: string
  steps: ExecutionStepRunDto[]
  onOpen: (s: ExecutionStepRunDto) => void
  executionId?: string
  // Render especial pra Mesa Redonda (step 1 do sdd-simple): agrupa por round.
  variant?: 'mesa' | 'flat'
  // Ordem -> tipo do step que NAO executou agente (RIC-227).
  kindByOrder?: Map<number, string>
}

function MacroSection({ macro, label, description, steps, onOpen, executionId, variant = 'flat', kindByOrder }: MacroSectionProps) {
  const [open, setOpen] = useState(false)
  const context = useContext(TimelineContext)
  const totalDur = steps.reduce((a, s) => a + (s.durationSeconds ?? 0), 0)
  const totalTokens = steps.reduce((a, s) => a + (s.tokensUsed ?? 0), 0)
  const latest = [...steps].sort((a, b) => b.startedAt.localeCompare(a.startedAt))[0]
  const status = latest ? stepStatus(latest) : 'Pending'
  const staged = context?.checklist?.stages?.some(stage => stage.stepOrder === macro)

  return (
    <div className={`tl-step macro st-${status.toLowerCase()}`}>
      <div className="tl-marker macro-marker"><StageNumber order={macro} compact /></div>
      <div className="macro-card">
        <div className="macro-head">
          {!staged && <StepCompletion steps={steps} label={label} />}
          <div className="macro-head-text">
            <div className="macro-head-title">
              <PoButton className="stage-heading" aria-expanded={open} aria-controls={`stage-history-${macro}`}
                onClick={() => setOpen(value => !value)}>
                <i className={`fa-solid fa-chevron-${open ? 'down' : 'right'}`} aria-hidden="true" />
                <b>Etapa <StageNumber order={macro} /> — <span>{label}</span></b>
              </PoButton>
              {steps.length > 1 && <span className="mesa-sub">{steps.length} tentativas</span>}
              {latest?.failed && <span className="u-t-failed">Última tentativa com falha</span>}
            </div>
            {description && <div className="macro-head-desc">{description}</div>}
          </div>
          <span className="tl-spacer"></span>
          <span className="mesa-budget">
            <i className="fa-regular fa-clock"></i> {steps.some(s => s.durationSeconds != null)
              ? `${Math.floor(totalDur / 60)}m${(totalDur % 60).toString().padStart(2, '0')}s` : '—'}
          </span>
          <span className="mono"><i className="fa-solid fa-coins" aria-hidden="true" /> <TokensValue value={describeTotalTokens(totalTokens, steps)} /> tokens</span>
        </div>
        {!steps.length && <p className="tl-summary">{context?.terminal
          ? 'Não iniciada — a execução foi encerrada antes desta etapa.'
          : 'Pendente — aguardando o fluxo chegar a esta etapa.'}</p>}
        <StageChecklist order={macro} />
        {open && <div id={`stage-history-${macro}`} className="stage-history" role="region" aria-label={`Histórico de ${label}`}>
          {!steps.length && <p className="muted">Nenhuma tentativa registrada.</p>}
          {variant === 'mesa'
          ? <MesaRoundsBody steps={steps} onOpen={onOpen} executionId={executionId} kindByOrder={kindByOrder} />
          : <FlatSubstepsBody steps={steps} onOpen={onOpen} executionId={executionId} kindByOrder={kindByOrder} />}
        </div>}
      </div>
    </div>
  )
}

/**
 * Limpa prefixos redundantes que o LLM escreve em outputSummary.
 * Casos comuns observados:
 *   "ProductOwner — Round 0: ..."         -> "Round 0: ..."
 *   "Round 1 / Requirements Analyst: ..." -> "..."
 *   "RequirementsAnalyst: ..."            -> "..."
 */
function cleanSummary(summary: string | null | undefined, agentName: string): string {
  if (!summary) return ''
  let s = summary.trim()
  const nameVariants = [
    agentName,
    agentName.replace(/([a-z])([A-Z])/g, '$1 $2'),  // "ProductOwner" -> "Product Owner"
    agentName.toLowerCase(),
  ]
  // Remove prefixos como "<AgentName>:" ou "<AgentName> —"
  for (const v of nameVariants) {
    s = s.replace(new RegExp(`^${escRe(v)}\\s*[—\\-:/]+\\s*`, 'i'), '')
  }
  // Remove "Round N /" / "Round N:" se vier no inicio
  s = s.replace(/^Round\s+\d+\s*[/—\-:]+\s*/i, '')
  // Re-aplica limpeza do nome se ele veio depois do "Round X /"
  for (const v of nameVariants) {
    s = s.replace(new RegExp(`^${escRe(v)}\\s*[—\\-:/]+\\s*`, 'i'), '')
  }
  return s.trim()
}
function escRe(s: string): string {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}

/**
 * Parse de summary estruturado (template novo). Aceita formato markdown leve:
 *   **O que fez:** descricao...
 *   **Decisao:** ...
 *   **Hand-off:** ...
 * Se nao encontrar nenhuma marca, retorna null (fallback para prose simples).
 */
interface ParsedSummary { sections: Array<{ label: string; body: string }> }
function parseStructured(summary: string): ParsedSummary | null {
  if (!summary) return null
  const re = /\*\*([^:*]+):\*\*\s*([\s\S]*?)(?=\n\s*\*\*[^:*]+:\*\*|$)/g
  const sections: ParsedSummary['sections'] = []
  let m: RegExpExecArray | null
  while ((m = re.exec(summary)) !== null) {
    sections.push({ label: m[1].trim(), body: m[2].trim() })
  }
  return sections.length ? { sections } : null
}

interface SubstepCardProps {
  s: ExecutionStepRunDto
  onOpen: (s: ExecutionStepRunDto) => void
  executionId?: string
  /** Tipo do step quando ele NAO executou agente (RIC-227). Ausente = trabalho de agente. */
  kind?: string
}

/** Sub-bloco editavel do sub-projeto. Mostra chip + lapis para abrir dropdown. */
function SubProjectEditor({ s, executionId, current }: { s: ExecutionStepRunDto; executionId: string; current: string | null }) {
  const [editing, setEditing] = useState(false)
  const { data: subProjects } = useSubProjects()
  const mut = useSetStepRunSubProject(executionId)
  const toast = useToast()

  const sorted = (subProjects ?? []).slice().sort((a, b) => a.name.localeCompare(b.name))

  const save = async (name: string | null) => {
    try {
      await mut.mutateAsync({ stepRunId: s.id, subProjectName: name })
      setEditing(false)
    } catch (e) {
      toast.error('Falha ao salvar o subprojeto', apiErrorMessage(e))
    }
  }

  if (!editing) {
    return (
      <span className="substep-section-body">
        {current ? (
          <span className="substep-sub-chip">{current}</span>
        ) : (
          <span className="substep-gap">
            <i className="fa-solid fa-triangle-exclamation"></i> Não declarado
          </span>
        )}
        {!s.subProjectName && current && (
          <span className="muted u-fs-10" style={{ marginLeft: 6 }}>(inferido)</span>
        )}
        <PoButton
          type="button"
          className="substep-sub-edit"
          title={current ? 'Trocar subprojeto' : 'Marcar subprojeto'}
          onClick={(e) => { e.stopPropagation(); setEditing(true) }}
        >
          <i className={`fa-solid ${current ? 'fa-pen' : 'fa-plus'}`}></i>
        </PoButton>
      </span>
    )
  }

  return (
    <span className="substep-section-body" onClick={(e) => e.stopPropagation()}>
      <PoSelect
        className="substep-sub-select"
        defaultValue={s.subProjectName ?? ''}
        disabled={mut.isPending}
        onChange={(e) => save(e.target.value || null)}
        autoFocus
      >
        <option value="">— sem subprojeto —</option>
        {sorted.map((sp) => (
          <option key={sp.id} value={sp.name}>{sp.name}</option>
        ))}
      </PoSelect>
      <PoButton
        type="button"
        className="substep-sub-edit"
        title="Cancelar"
        onClick={(e) => { e.stopPropagation(); setEditing(false) }}
        disabled={mut.isPending}
      >
        <i className="fa-solid fa-xmark"></i>
      </PoButton>
      {mut.isPending && <i className="fa-solid fa-circle-notch fa-spin muted" style={{ marginLeft: 6 }}></i>}
    </span>
  )
}

/** Agentes que SO trabalham em 1 subprojeto (UI auto-tag mesmo sem dado). */
const UNAMBIGUOUS_AGENT_SUBPROJECT: Record<string, string> = {
  FrontendSpecialist: 'FrontEnd',
  TestAutomation: 'UI-Automation',
}

/** Agentes "multi-alvo" cujo step DEVERIA ter subProjectName declarado e
 *  quando vem null e suspeito (vamos sinalizar como gap pro operador). */
const MULTI_TARGET_AGENTS = new Set(['ExpertDeveloper'])

/** Rotulo do selo exibido quando o step NAO executou agente (RIC-227). Sem ele,
 *  um no que so decidiu a rota ficava indistinguivel de trabalho entregue. */
const NON_AGENT_STEP_LABEL: Record<string, string> = {
  RoutingDecision: 'decisão de rota — nenhum agente executou',
  Convergence: 'convergência de ramos — nenhum agente executou',
}

/** Card renderizado para cada substep (Mesa Redonda ou flat).
 *  Layout em 2 linhas: cabecalho com avatar+nome+meta; corpo com summary limpo. */
function SubstepCard({ s, onOpen, executionId, kind }: SubstepCardProps) {
  const timeline = useContext(TimelineContext)
  const status = stepStatus(s)
  const color = agentColor(s.agentName)
  const nonAgentLabel = kind ? NON_AGENT_STEP_LABEL[kind] : undefined
  const cleaned = cleanSummary(s.outputSummary, s.agentName)
  const structured = parseStructured(s.outputSummary ?? '')

  // Auto-tag de subproject para agentes unambiguous quando o dado nao veio.
  const inferredSub = s.subProjectName ?? timeline?.selectedSubProject ?? UNAMBIGUOUS_AGENT_SUBPROJECT[s.agentName] ?? null
  // Gap detectado: macro Step 4 (impl), agente multi-alvo sem subProject.
  const macroStep = Math.floor(s.stepOrder)
  const subGap = !inferredSub && macroStep === 4 && MULTI_TARGET_AGENTS.has(s.agentName)
  // Mostra editor sempre que tivermos executionId — usuario pode adicionar / trocar.
  const showSubEditor = !!executionId && (inferredSub || subGap || macroStep === 4)

  return (
    <div
      className={`substep-card st-${status.toLowerCase()}${s.retries > 0 ? ' has-retry' : ''}`}
      onClick={() => onOpen(s)}
    >
      <div className="substep-head">
        <StepCompletion steps={[s]} label={s.agentName} />
        <span className="ms-av" style={{ background: color }}>{agentShort(s.agentName)}</span>
        <b className="substep-agent">{s.agentName}</b>
        <StageNumber className="ms-order" order={s.stepOrder} />
        {s.isSkipped && (
          <span className="substep-nonagent-chip" title="O fluxo seguiu por outra rota; nada rodou nesta etapa">
            <i className="fa-solid fa-forward"></i>&nbsp;etapa pulada
          </span>
        )}
        {!s.isSkipped && nonAgentLabel && (
          <span className="substep-nonagent-chip" title={nonAgentLabel}>
            <i className="fa-solid fa-code-branch"></i>&nbsp;{nonAgentLabel}
          </span>
        )}
        {s.subProjectName && <span className="substep-sub-chip">{s.subProjectName}</span>}
        <span className="tl-spacer"></span>
        {s.retries > 0 && (
          <span className="ms-retry"><i className="fa-solid fa-rotate"></i>{s.retries}</span>
        )}
        {(s.tokensUsed > 0 || s.tokensNotMeasured) && (
          <span className="muted u-fs-11"><i className="fa-solid fa-coins"></i> <TokensValue value={stepTokens(s)} /></span>
        )}
        <span className="ms-dur">{fmtDur(s.durationSeconds)}</span>
      </div>
      <StepFailure step={s} />
      <div className={`substep-body${structured ? ' structured' : ''}`}>
        {/* Sub-projeto sempre primeiro quando presente — ajuda operador a saber ONDE foi tocado.
            Quando o dado nao veio, exibe inferido (FrontendSpecialist -> FrontEnd) ou marca gap.
            Quando executionId esta presente (Portal Admin), permite edicao inline. */}
        {showSubEditor && executionId ? (
          <div className="substep-section">
            <span className="substep-section-label">Subprojeto</span>
            <SubProjectEditor s={s} executionId={executionId} current={inferredSub} />
          </div>
        ) : inferredSub ? (
          <div className="substep-section">
            <span className="substep-section-label">Subprojeto</span>
            <span className="substep-section-body">
              <span className="substep-sub-chip">{inferredSub}</span>
              {!s.subProjectName && (
                <span className="muted u-fs-10" style={{ marginLeft: 6 }}>({timeline?.selectedSubProject ? 'definido na execução' : 'inferido pelo papel'})</span>
              )}
            </span>
          </div>
        ) : null}
        {/* Output do agente (estruturado se template; senao cleaned). */}
        {structured ? (
          structured.sections.map((sec, i) => (
            <div className="substep-section" key={i}>
              <span className="substep-section-label">{sec.label}</span>
              <span className="substep-section-body">{sec.body}</span>
            </div>
          ))
        ) : cleaned ? (
          <div className="substep-section">
            <span className="substep-section-label">O que fez</span>
            <span className="substep-section-body">{cleaned}</span>
          </div>
        ) : (
          /* Sem resumo, nao inferir o papel pelo numero interno. */
          <div className="substep-section">
            <span className="substep-section-label">Propósito</span>
            <span className="substep-section-body substep-no-detail">
              Sem detalhes registrados pelo agente.
            </span>
          </div>
        )}
      </div>
    </div>
  )
}

function FlatSubstepsBody({ steps, onOpen, executionId, kindByOrder }: { steps: ExecutionStepRunDto[]; onOpen: (s: ExecutionStepRunDto) => void; executionId?: string; kindByOrder?: Map<number, string> }) {
  return (
    <div className="mesa-body">
      <div className="substep-stack">
        {steps.map((s, i) => (
          <SubstepCard key={i} s={s} onOpen={onOpen} executionId={executionId} kind={kindByOrder?.get(s.stepOrder)} />
        ))}
      </div>
    </div>
  )
}

function MesaRoundsBody({ steps, onOpen, executionId, kindByOrder }: { steps: ExecutionStepRunDto[]; onOpen: (s: ExecutionStepRunDto) => void; executionId?: string; kindByOrder?: Map<number, string> }) {
  // Agrupa por round: 1.0 → round 0, 1.99 → encerramento, 1.RP → round R
  const rounds: Record<string, ExecutionStepRunDto[]> = {}
  steps.forEach((s) => {
    const parts = String(s.stepOrder).split('.')
    const r = parts[1] ?? '0'
    const roundKey = r === '99' ? '99' : r.length >= 2 ? r[0] : r
    ;(rounds[roundKey] = rounds[roundKey] || []).push(s)
  })
  const roundKeys = Object.keys(rounds).sort((a, b) => Number(a) - Number(b))
  const roundLabel = (r: string) =>
    r === '0' ? 'Round 0 — Product Owner apresenta o contexto'
    : r === '99' ? 'Encerramento — consenso da Mesa'
    : `Round ${r}`
  const roundDesc = (r: string) =>
    r === '0' ? 'A Mesa abre, o Product Owner descreve a demanda para os outros agentes.'
    : r === '99' ? 'O Facilitador consolida votos e fecha a rodada com consenso.'
    : 'Cada agente apresenta sua visão e vota APROVO / AJUSTAR / REPROVO.'

  return (
    <div className="mesa-body">
      {roundKeys.map((rk) => (
        <div className="mesa-round" key={rk}>
          <div className="mesa-round-label">
            <span className="mesa-round-dot"></span>
            <span>
              <b>{roundLabel(rk)}</b>
              <span className="muted u-fs-11" style={{ marginLeft: 8 }}>
                {rounds[rk].length} subagente{rounds[rk].length !== 1 ? 's' : ''}
              </span>
              <div className="muted u-fs-11">{roundDesc(rk)}</div>
            </span>
          </div>
          <div className="substep-stack">
            {rounds[rk].map((s, i) => (
              <SubstepCard key={i} s={s} onOpen={onOpen} executionId={executionId} kind={kindByOrder?.get(s.stepOrder)} />
            ))}
          </div>
        </div>
      ))}
    </div>
  )
}

export interface StepRunTimelineProps {
  activityId?: string
  selectedSubProject?: string | null
  checklist?: ExecutionChecklistDto | null
  stepRuns: ExecutionStepRunDto[]
  /** Nome do workflow para resolver os labels macro (basic/middle/sdd-simple). */
  workflowName?: string
  /** Id da execucao — habilita edicao inline do sub-projeto dos stepRuns. */
  executionId?: string
  /** Plano fotografado (RIC-131): rotula macros de workflows criados no builder. */
  plannedSteps?: ExecutionPlannedStepDto[] | null
  /** Resultados registrados pelo runtime (RIC-227): trazem o `kind` de cada step,
   *  que distingue trabalho de agente de passagem estrutural do grafo. */
  steps?: ExecutionStepDto[] | null
  status?: ExecutionStatus
  failureReason?: string | null
}

export function StepRunTimeline({ stepRuns, workflowName, executionId, activityId, plannedSteps, steps, status, failureReason, checklist, selectedSubProject }: StepRunTimelineProps) {
  const [modal, setModal] = useState<ExecutionStepRunDto | null>(null)
  const sorted = [...stepRuns].sort((a, b) => a.stepOrder - b.stepOrder)
  const sequence = createStepSequence(plannedSteps ?? [], stepRuns)
  const failedRunId = [...stepRuns].filter(run => run.failed).sort((a, b) => b.startedAt.localeCompare(a.startedAt))[0]?.id

  // Só entram os steps que NAO executaram agente — os demais nao ganham selo.
  const kindByOrder = new Map<number, string>()
  for (const s of steps ?? []) {
    if (s.kind && s.kind !== 'AgentRun') kindByOrder.set(s.stepOrder, s.kind)
  }

  // Rotulo macro derivado do plano: primeiro agente de cada parte inteira.
  const plannedLabels = new Map<number, string>()
  for (const p of plannedSteps ?? []) {
    const macro = p.order
    if (!plannedLabels.has(macro) && p.agentName) plannedLabels.set(macro, p.agentName)
  }

  // Agrupa por macro-step (parte inteira do stepOrder).
  const byMacro: Record<number, ExecutionStepRunDto[]> = {}
  sorted.forEach((s) => {
    const macro = sequence.owner(s.stepOrder)
    ;(byMacro[macro] = byMacro[macro] || []).push(s)
  })
  const macros = sequence.orders

  if (!macros.length) {
    return <div className="u-empty-block">Nenhuma etapa registrada ainda.</div>
  }

  return (
    <TimelineContext.Provider value={{ sequence, failureReason, failedRunId, checklist, selectedSubProject, activityId, executionId,
      terminal: ['Failed', 'Cancelled', 'Rejected', 'Completed'].includes(status ?? '') }}>
      <div className="timeline">
        {macros.map((m) => {
          const steps = byMacro[m] ?? []
          const label = macroLabel(workflowName, m, plannedLabels)
          const managed = ['ExpertDeveloper', 'FrontendSpecialist', 'CodeReviewer', 'ProductOwnerFinal'].includes(label)
          if (!steps.length && !managed) {
            const terminal = ['Failed', 'Cancelled', 'Rejected', 'Completed'].includes(status ?? '')
            return <div key={m} className="tl-step st-pending">
              <div className="tl-marker"><i className="fa-solid fa-clock" /></div>
              <div className="tl-card">
                <div className="tl-card-top"><StepCompletion steps={[]} label={label} /><StageNumber className="tl-order" order={m} /><b>{label}</b></div>
                <div className="tl-summary">{terminal ? 'Não iniciada — a execução foi encerrada antes desta etapa.' : 'Pendente — aguardando o fluxo chegar a esta etapa.'}</div>
                <StageChecklist order={m} />
              </div>
            </div>
          }
          // Step 1 do sdd-simple usa render rico de rounds; demais usam flat.
          const variant: 'mesa' | 'flat' =
            workflowName === 'sdd-simple' && m === 1 ? 'mesa' : 'flat'
          // Se a macro tem apenas 1 subetapa e o rótulo é o próprio agente, renderiza simples (StepNode).
          if (!managed && steps.length === 1 && (label === steps[0].agentName || label.toLowerCase() === 'etapa ' + m)) {
            return <StepNode key={m} s={steps[0]} onOpen={setModal} />
          }
          return (
            <MacroSection
              key={m}
              macro={m}
              label={label}
              description={plannedSteps?.length ? undefined : macroDescription(workflowName, m)}
              steps={steps}
              onOpen={setModal}
              executionId={executionId}
              variant={variant}
              kindByOrder={kindByOrder}
            />
          )
        })}
      </div>
      <StepModal step={modal} onClose={() => setModal(null)} />
    </TimelineContext.Provider>
  )
}
