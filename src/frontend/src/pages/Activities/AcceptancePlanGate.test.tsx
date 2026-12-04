import { render, screen, fireEvent } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { AcceptancePlanGate, acceptancePlanDetails, defaultApprovedCriteria, type AcceptancePlanDetails } from './AcceptancePlanGate'

it('apresenta as tarefas do agente antes da aprovacao humana', () => {
  const ownPlan: AcceptancePlanDetails = { kind: 'acceptance-plan', scopeId: 'backend-scope', agentName: 'ExpertDeveloper',
    criteria: [{ id: 'ac-1', title: 'Contrato', implemented: false, tasks: ['Implementar endpoint e teste'] }] }
  render(<AcceptancePlanGate plan={ownPlan} selected={['ac-1']} onChange={vi.fn()} disabled={false} />)
  expect(screen.getByText('Plano de ExpertDeveloper')).toBeInTheDocument()
  expect(screen.getByText('Implementar endpoint e teste')).toBeInTheDocument()
})

it('aceita ausencia de impacto somente com justificativa explicita', () => {
  expect(acceptancePlanDetails(JSON.stringify({ kind: 'acceptance-plan', scopeId: 'none', criteria: [] }))).toBeNull()
  const noImpact = acceptancePlanDetails(JSON.stringify({ kind: 'acceptance-plan', scopeId: 'none', criteria: [],
    noImpactReason: 'Contrato existente; mudanca somente na interface' }))
  expect(noImpact).not.toBeNull()
  expect(defaultApprovedCriteria(noImpact!)).toEqual([])
})

const plan: AcceptancePlanDetails = { kind: 'acceptance-plan', scopeId: 'scope', criteria:
  Array.from({ length: 5 }, (_, i) => ({ id: `ac-${i + 1}`, title: `CA-0${i + 1}`, implemented: i > 0 })) }

describe('Aprovação humana do plano', () => {
  it('propõe os quatro implementados e preserva o quinto como pendente', () => {
    const selected = defaultApprovedCriteria(plan)
    expect(selected).toEqual(['ac-2', 'ac-3', 'ac-4', 'ac-5'])
    render(<AcceptancePlanGate plan={plan} selected={selected} onChange={vi.fn()} disabled={false} />)
    expect(screen.getByText('4 de 5 CAs no escopo aprovado.')).toBeInTheDocument()
    expect(screen.getAllByRole('checkbox')[0]).not.toBeChecked()
    expect(screen.getAllByRole('checkbox')[1]).toBeChecked()
  })
  it('permite ao humano incluir o CA pendente e bloqueia alteração depois de decidir', () => {
    const change = vi.fn()
    const { rerender } = render(<AcceptancePlanGate plan={plan} selected={['ac-2']} onChange={change} disabled={false} />)
    fireEvent.click(screen.getAllByRole('checkbox')[0])
    expect(change).toHaveBeenCalledWith(['ac-2', 'ac-1'])
    rerender(<AcceptancePlanGate plan={plan} selected={['ac-2']} onChange={change} disabled />)
    expect(screen.getAllByRole('checkbox')[0]).toBeDisabled()
  })
  it('um plano novo propõe todos os CAs para execução e não aceita detalhes inválidos', () => {
    expect(defaultApprovedCriteria({ ...plan, criteria: plan.criteria.map(c => ({ ...c, implemented: false })) })).toHaveLength(5)
    expect(acceptancePlanDetails('{"kind":"acceptance-plan"}')).toBeNull()
    expect(acceptancePlanDetails(JSON.stringify(plan))).toEqual(plan)
  })
})
