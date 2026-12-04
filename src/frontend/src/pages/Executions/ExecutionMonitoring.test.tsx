import { cleanup, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ActivityDto, ExecutionChecklistDto, ExecutionDto } from '../../types/api'
import { ExecutionDetail } from './ExecutionDetail'
import { ActivityLivePage } from '../Activities/ActivityLivePage'

const state = vi.hoisted(() => ({ execution: null as ExecutionDto | null, checklist: null as ExecutionChecklistDto | null }))
vi.mock('../../hooks/useExecutions', () => ({ useExecution: () => ({ data: state.execution }), useApproveExecutionStep: () => ({ mutateAsync: vi.fn() }) }))
vi.mock('../../hooks/useActivities', () => ({ useActivity: () => ({ data: { id: 'activity', code: 'DRHOPERACAO-919', lastExecutionId: 'execution' } as ActivityDto }) }))
vi.mock('../../hooks/useActivityLiveRealtime', () => ({ useActivityLiveRealtime: vi.fn() }))
vi.mock('../../hooks/useExecutionChecklist', () => ({ useExecutionChecklist: () => ({ data: state.checklist }) }))
vi.mock('../../hooks/useExecutionProgress', () => ({ useExecutionProgress: () => ({ data: [] }) }))
vi.mock('../../components/feedback/Feedback', () => ({ useToast: () => ({ success: vi.fn(), error: vi.fn() }) }))
vi.mock('./ExecutionGatePanel', () => ({ ExecutionGatePanel: () => null }))
vi.mock('../Activities/GateTimelinePanel', () => ({ GateTimelinePanel: () => null }))
vi.mock('../Activities/LaunchCliModal', () => ({ LaunchCliModal: () => null }))

describe('monitoramento da DRHOPERACAO-919', () => {
  afterEach(cleanup)
  it.each([['historico', ExecutionDetail], ['ao vivo', ActivityLivePage]])('%s preserva tokens, chamadas encerradas e checklist pendente', (_, Page) => {
    state.execution = {
      id: 'execution', workflowId: 'basic-backend', status: 'Completed', context: '', projects: [],
      startedAt: '2026-11-02T17:59:55Z', duration: '01:51:43', totalTokens: 605428, totalCostUsd: 0.5,
      steps: [], plannedSteps: [
        { order: 4, agentName: 'ExpertDeveloper', requiresApproval: true },
        { order: 5, agentName: 'ProductOwnerFinal', requiresApproval: true },
      ],
      stepRuns: [
        { id: 'dev', stepOrder: 4, agentName: 'ExpertDeveloper', startedAt: '2026-11-02T17:59:56Z', endedAt: '2026-11-02T18:03:40Z', tokensUsed: 186085, costUsd: 0, retries: 0 },
        { id: 'po', stepOrder: 5, agentName: 'ProductOwnerFinal', startedAt: '2026-11-02T19:48:26Z', endedAt: '2026-11-02T19:51:37Z', tokensUsed: 419343, costUsd: 0, retries: 0 },
      ],
      actions: [{ actionId: 'check', actionType: 'checklist.verify', target: 'DRHOPERACAO-919', status: 'Failed', error: '8 itens pendentes', startedAt: '', completedAt: '' }],
    }
    state.checklist = { executionId: 'execution', issue: 'DRHOPERACAO-919', criteriaSource: 'Issue',
      isComplete: false, pendingCount: 8, updatedAt: '', items: Array.from({ length: 8 }, (_, i) => ({
        id: `item-${i}`, kind: 'Criterion', isFixed: false, title: `Critério ${i + 1}`, order: i, checked: false,
      })) }
    render(<MemoryRouter><Page /></MemoryRouter>)
    expect(screen.queryByText('Grafo da execução')).not.toBeInTheDocument()
    expect(screen.queryByText('Custo')).not.toBeInTheDocument()
    expect(screen.queryByText('Custo total')).not.toBeInTheDocument()
    expect(screen.getByText('605k')).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'ExpertDeveloper: execução concluída' })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: 'ProductOwnerFinal: execução concluída' })).toBeChecked()
    expect(within(screen.getByTestId('execution-checklist')).getAllByRole('checkbox').every(box => !(box as HTMLInputElement).checked)).toBe(true)
    expect(screen.getAllByText('Encerrada com pendências').length).toBeGreaterThan(0)
    expect(screen.getByRole('status')).toHaveTextContent('8 itens pendentes')
  })
})
