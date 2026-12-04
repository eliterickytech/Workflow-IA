import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { GateTimelinePanel } from './GateTimelinePanel'
import type { ExecutionGateDto } from '../../types/api'

const state = vi.hoisted(() => ({ gates: [] as ExecutionGateDto[], decide: vi.fn() }))
vi.mock('../../hooks/useExecutionGates', () => ({
  useGatesByActivity: () => ({ data: state.gates, isFetching: false }), useGateRealtime: vi.fn(),
  useDecideGate: () => ({ mutateAsync: state.decide, isPending: false }),
}))
vi.mock('../../components/feedback/Feedback', () => ({ useToast: () => ({ error: vi.fn() }) }))

beforeEach(() => {
  state.decide.mockReset()
  state.decide.mockResolvedValue({})
  state.gates = [{ id: 'g', executionId: 'e', activityId: 'a', gateName: 'step-4-acceptance-plan', status: 'Pending', stepOrder: 4,
    requestedAt: new Date().toISOString(), details: JSON.stringify({ kind: 'acceptance-plan', scopeId: 'scope', criteria:
      Array.from({ length: 5 }, (_, i) => ({ id: `ac-${i + 1}`, title: `CA-0${i + 1}`, implemented: i > 0 })) }) } as ExecutionGateDto]
})

describe('gate do plano dentro do item 2', () => {
  it('envia somente os quatro CAs propostos na decisao humana', async () => {
    render(<MemoryRouter><GateTimelinePanel activityId="a" executionId="e" planOnlyStepOrder={4} embedded /></MemoryRouter>)
    await userEvent.click(screen.getByRole('button', { name: 'Aprovar CAs selecionados' }))
    expect(state.decide).toHaveBeenCalledWith(expect.objectContaining({ gateId: 'g', verdict: 'approved', approvedCriterionIds: ['ac-2', 'ac-3', 'ac-4', 'ac-5'] }))
  })
  it('nao duplica o gate do plano fora da etapa', () => {
    render(<MemoryRouter><section aria-label="Gates externos"><GateTimelinePanel activityId="a" executionId="e" hideAcceptancePlans /></section>
      <section aria-label="Item 2"><GateTimelinePanel activityId="a" executionId="e" planOnlyStepOrder={4} embedded /></section></MemoryRouter>)
    expect(within(screen.getByRole('region', { name: 'Gates externos' })).queryAllByRole('checkbox')).toHaveLength(0)
    expect(within(screen.getByRole('region', { name: 'Item 2' })).getAllByRole('checkbox')).toHaveLength(5)
  })
})
