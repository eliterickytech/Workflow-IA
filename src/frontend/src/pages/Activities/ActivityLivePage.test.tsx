import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ActivityDto, ExecutionDto, ExecutionGateDto } from '../../types/api'
import { ActivityLivePage } from './ActivityLivePage'

const state = vi.hoisted(() => ({ execution: undefined as ExecutionDto | undefined, lastExecutionStatus: undefined as string | undefined,
  gates: [] as ExecutionGateDto[], decide: vi.fn(),
}))
vi.mock('../../hooks/useActivities', () => ({ useActivity: () => ({ data: {
  id: 'a1', code: 'DRH-1', title: 'Atividade', isActive: true, lastExecutionId: state.execution?.id, lastExecutionStatus: state.lastExecutionStatus,
} as ActivityDto }) }))
vi.mock('../../hooks/useExecutions', () => ({ useExecution: () => ({ data: state.execution }), useApproveExecutionStep: () => ({ mutateAsync: vi.fn() }) }))
vi.mock('../../hooks/useActivityLiveRealtime', () => ({ useActivityLiveRealtime: vi.fn() }))
vi.mock('../../components/feedback/Feedback', () => ({ useToast: () => ({ success: vi.fn(), error: vi.fn() }) }))
vi.mock('../Executions/ExecutionStageTimeline', () => ({ ExecutionStageTimeline: () => <div data-testid="stage-timeline">Linha do tempo das etapas</div> }))
vi.mock('../Executions/ExecutionProgressPanel', () => ({ ExecutionProgressPanel: () => null }))
vi.mock('../../hooks/useExecutionGates', () => ({
  useGatesByActivity: () => ({ data: state.gates, isFetching: false }),
  useGateRealtime: vi.fn(),
  useDecideGate: () => ({ mutateAsync: state.decide, isPending: false }),
}))
vi.mock('./LaunchCliModal', () => ({ LaunchCliModal: () => <div role="dialog">Executar atividade</div> }))

function renderPage() {
  return render(<MemoryRouter initialEntries={['/activities/a1/live']}>
    <Routes><Route path="/activities/:id/live" element={<ActivityLivePage />} /></Routes>
  </MemoryRouter>)
}

describe('atividade ao vivo como tela principal', () => {
  beforeEach(() => { state.execution = undefined; state.lastExecutionStatus = undefined; state.gates = []; state.decide.mockReset().mockResolvedValue({}) })

  it('permite iniciar uma atividade ainda sem execucao na propria tela', async () => {
    const user = userEvent.setup()
    renderPage()
    await user.click(screen.getByRole('button', { name: 'Executar' }))
    expect(screen.getByRole('dialog')).toHaveTextContent('Executar atividade')
  })

  it.each(['Running', 'Completed', 'Failed', 'Cancelled', 'Rejected'] as const)('remove os atalhos historicos em %s e preserva a linha do tempo', status => {
    state.execution = {
      id: 'e1', workflowId: 'w', status, context: '', projects: [], steps: [], actions: [], artifacts: [],
      totalTokens: 0, totalCostUsd: 0, startedAt: '2026-11-04T00:00:00Z', duration: '00:00:10', stepRuns: [], plannedSteps: [],
    }
    renderPage()
    expect(screen.queryByRole('button', { name: /detalhe hist[oó]rico/i })).not.toBeInTheDocument()
    expect(screen.getByTestId('stage-timeline')).toBeInTheDocument()
    const button = screen.getByRole('button', { name: 'Reexecutar' })
    if (['Running', 'Completed', 'Cancelled'].includes(status)) expect(button).toBeDisabled()
    else expect(button).toBeEnabled()
  })

  it.each([{ order: 4, label: 'Etapa 1 de 3' }, { order: 5, label: 'Etapa 2 de 3' }])('mantem uma unica aprovacao no card $label', async ({ order, label }) => {
    const user = userEvent.setup()
    state.execution = {
      id: 'e1', workflowId: 'w', status: 'AwaitingApproval', context: '', projects: [], steps: [], actions: [], artifacts: [],
      totalTokens: 0, totalCostUsd: 0, startedAt: '2026-11-04T00:00:00Z', duration: '00:00:10', stepRuns: [],
      plannedSteps: [
        { order: 4, agentName: 'ExpertDeveloper', requiresApproval: true },
        { order: 5, agentName: 'CodeReviewer', requiresApproval: true },
        { order: 6, agentName: 'ProductOwnerFinal', requiresApproval: true },
      ],
    }
    state.gates = [{ id: 'gate-1', executionId: 'e1', activityId: 'a1', gateName: `step-${order}`,
      status: 'Pending', requestedAt: '2026-11-04T00:00:00Z' } as ExecutionGateDto]
    renderPage()
    expect(screen.queryByText('Execução parada — aguardando sua decisão')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Aprovar e continuar' })).not.toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Aprovar' })).toHaveLength(1)
    expect(screen.getAllByRole('button', { name: 'Rejeitar' })).toHaveLength(1)
    const stage = screen.getByText(label).closest('.gate-card') as HTMLElement
    expect(within(stage).getByRole('button', { name: 'Ajustar' })).toBeDisabled()
    await user.click(within(stage).getByRole('button', { name: 'Aprovar' }))
    expect(state.decide).toHaveBeenCalledWith({ executionId: 'e1', gateId: 'gate-1', verdict: 'approved', comment: undefined })
  })

  it.each(['Completed', 'Cancelled'])('impede nova execucao em %s mesmo antes de carregar a execucao', async status => {
    state.lastExecutionStatus = status
    const user = userEvent.setup()
    renderPage()
    const button = screen.getByRole('button', { name: 'Executar' })
    expect(button).toBeDisabled()
    await user.click(button)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
