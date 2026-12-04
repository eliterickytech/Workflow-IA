import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ExecutionProgressRun } from '../../hooks/useExecutionProgress'
import { ExecutionProgressPanel } from './ExecutionProgressPanel'

const state = vi.hoisted(() => ({ data: [] as ExecutionProgressRun[], isError: false, live: false }))
vi.mock('../../hooks/useExecutionProgress', () => ({
  useExecutionProgress: (_id: string, live: boolean) => { state.live = live; return { data: state.data, isError: state.isError, isLoading: false } },
}))
const run = (overrides: Partial<ExecutionProgressRun> = {}): ExecutionProgressRun => ({
  runId: 'a', executionId: 'e', stepOrder: 4, agentName: 'Backend',
  startedAt: '2026-11-01T12:00:00Z', updatedAt: '2026-11-01T12:00:10Z', endedAt: null,
  status: 'Running', phase: 'IndexingRepository', cliStartedAt: null,
  firstOutputAt: null, lastOutputAt: null, toolCalls: 0, currentAction: null,
  phases: [{ name: 'IndexingRepository', startedAt: '2026-11-01T12:00:00Z', endedAt: null }], ...overrides,
})
const props = { executionId: 'e', status: 'Running' as const, startedAt: '2026-11-01T11:59:00Z' }

describe('ExecutionProgressPanel', () => {
  it('mostra creditos sem converter em tokens ou dolares e identifica a sessao', () => {
    state.data = [run({ cli: { tool: 'kiro', engine: 'V3', requestedModel: 'auto', channel: 'Remote', executor: 'worker-2', externalSessionId: 'sess_test', credits: 0.25 } })]
    render(<ExecutionProgressPanel {...props} />)
    expect(screen.getByText('Creditos Kiro: 0,25')).toBeInTheDocument()
    expect(screen.getByText('Canal: Remoto · Executor: worker-2')).toBeInTheDocument()
    expect(screen.getByText('Sessao externa: sess_test')).toBeInTheDocument()
    expect(screen.getByText(/Motor V3.*Modelo solicitado: auto/)).toBeInTheDocument()
  })
  it('credito ausente permanece nao medido', () => {
    state.data = [run({ cli: { tool: 'kiro', engine: 'V3', channel: 'Local', executor: 'host' } })]
    render(<ExecutionProgressPanel {...props} />)
    expect(screen.getByText('Creditos Kiro: nao medidos')).toBeInTheDocument()
  })
  it('usa a posição do plano mesmo quando a ordem interna começa em quatro', () => {
    state.data = [run()]
    render(<ExecutionProgressPanel {...props} plannedSteps={[
      { order: 4, agentName: 'Backend', requiresApproval: true },
      { order: 5, agentName: 'Final', requiresApproval: true },
    ]} />)
    expect(screen.getByText('Etapa 1 de 2 · Backend')).toBeInTheDocument()
  })
  beforeEach(() => { state.data = []; state.isError = false; vi.useFakeTimers(); vi.setSystemTime(new Date('2026-11-01T12:01:00Z')) })
  afterEach(() => { cleanup(); vi.useRealTimers() })
  it('distingue ausencia de sinal de travamento e mostra fase medida', () => {
    state.data = [run()]
    render(<ExecutionProgressPanel {...props} />)
    expect(screen.getByText('Localizando arquivos no repositório')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Sem novos eventos há 50s')
    expect(screen.getByRole('status')).toHaveTextContent('não confirma travamento')
    expect(screen.getByText(/Antes da primeira etapa/)).toHaveTextContent('1min 0s')
  })
  it('mostra todos os ramos ativos e preserva a ultima ação como observada', () => {
    state.data = [run({ currentAction: 'Lendo arquivo' }), run({ runId: 'b', agentName: 'Frontend' })]
    render(<ExecutionProgressPanel {...props} />)
    expect(screen.getByText('Etapa 4 · Backend')).toBeInTheDocument()
    expect(screen.getByText('Etapa 4 · Frontend')).toBeInTheDocument()
    expect(screen.getByText('Última ação observada: Lendo arquivo')).toBeInTheDocument()
  })
  it('para consulta automática na aprovação e mostra o motivo da espera', () => {
    render(<ExecutionProgressPanel {...props} status="AwaitingApproval" />)
    expect(state.live).toBe(false)
    expect(screen.getByText('Aguardando sua aprovação para continuar.')).toBeInTheDocument()
  })
  it('execução antiga nao recebe tempos inventados e fila continua visivel', () => {
    render(<ExecutionProgressPanel {...props} isQueued />)
    expect(screen.getByText(/Na fila do worker/)).toBeInTheDocument()
    expect(screen.getByText(/Aguardando o primeiro evento/)).toBeInTheDocument()
  })
  it('erro de consulta nao e confundido com progresso', () => {
    state.isError = true
    render(<ExecutionProgressPanel {...props} />)
    expect(screen.getByRole('alert')).toHaveTextContent('podem estar desatualizados')
  })
  it('apos falha nao mostra o ultimo estado como trabalho ainda em execução', () => {
    state.data = [run()]
    render(<ExecutionProgressPanel {...props} status="Failed" />)
    expect(state.live).toBe(false)
    expect(screen.getByText(/Último estado registrado:/)).toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })
})
