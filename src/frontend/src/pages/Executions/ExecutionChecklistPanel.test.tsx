import { render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ExecutionChecklistDto } from '../../types/api'
import { ExecutionChecklistList, ExecutionChecklistPanel } from './ExecutionChecklistPanel'

const state = vi.hoisted(() => ({
  data: null as ExecutionChecklistDto | null,
  calls: [] as Array<{ id: string | null | undefined; live: boolean }>,
}))

vi.mock('../../hooks/useExecutionChecklist', () => ({
  useExecutionChecklist: (id: string | null | undefined, live: boolean) => {
    state.calls.push({ id, live })
    return { data: state.data }
  },
}))

const checklist = (overrides: Partial<ExecutionChecklistDto> = {}): ExecutionChecklistDto => ({
  executionId: 'e1',
  issue: 'DRH-1',
  criteriaSource: 'Issue',
  isComplete: false,
  pendingCount: 3,
  updatedAt: '2026-11-01T12:00:00Z',
  items: [
    { id: 'branch', kind: 'Branch', isFixed: true, title: 'Criar a branch', order: 10, checked: true,
      checkedAt: '2026-11-01T12:00:00Z', checkedBy: 'system', evidence: 'hr-ui: branch DRH-1 criada de origin/develop' },
    { id: 'ac-1', kind: 'Criterion', isFixed: false, title: 'Filtro visivel', order: 100, checked: false },
    { id: 'pull-request', kind: 'PullRequest', isFixed: true, title: 'Abrir o PR', order: 900, checked: false },
    { id: 'tracker-comment', kind: 'TrackerComment', isFixed: true, title: 'Resumo na ISSUE', order: 910, checked: false },
  ],
  ...overrides,
})

describe('ExecutionChecklistList', () => {
  it('mostra tarefas com evidencias sem marcar os criterios de aceite', () => {
    const data = checklist()
    data.items.push({ id: 'step-1', kind: 'Step', isFixed: false, title: 'Implementar contador', order: 140,
      checked: true, checkedBy: 'agent', evidence: 'Counter.cs e CounterTests aprovados' })
    render(<ExecutionChecklistList checklist={data} />)
    expect(screen.getByRole('checkbox', { name: 'Implementar contador' })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: 'Filtro visivel' })).not.toBeChecked()
    expect(screen.getByText('tarefa')).toBeInTheDocument()
    expect(screen.getByText(/e tarefas de desenvolvimento/)).toBeInTheDocument()
  })

  it('mostra checkbox somente leitura, evidencia de quem marcou e o tipo do item', () => {
    render(<ExecutionChecklistList checklist={checklist()} />)

    const boxes = screen.getAllByRole('checkbox')
    expect(boxes).toHaveLength(4)
    boxes.forEach((box) => expect(box).toBeDisabled())
    expect(screen.getByRole('checkbox', { name: 'Criar a branch' })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: 'Filtro visivel' })).not.toBeChecked()
    expect(screen.getByText(/branch DRH-1 criada de origin\/develop/)).toBeInTheDocument()
    expect(screen.getByText('1/4')).toBeInTheDocument()

    const criterion = screen.getByRole('checkbox', { name: 'Filtro visivel' }).closest('li') as HTMLElement
    expect(within(criterion).getByText('dinâmico')).toBeInTheDocument()
    expect(screen.getAllByText('fixo')).toHaveLength(3)
    expect(criterion).toHaveAttribute('title', 'Pendente')
  })

  it('sem criterios mostra o marcador de espera dos passos do agente', () => {
    render(<ExecutionChecklistList checklist={checklist({
      criteriaSource: 'AgentSteps',
      items: [{ id: 'steps-pending', kind: 'AwaitingSteps', isFixed: false,
        title: 'Aguardando os passos de desenvolvimento do agente', order: 100, checked: false }],
    })} />)

    expect(screen.getByText(/passos registrados pelo agente/)).toBeInTheDocument()
    expect(screen.getByText('Aguardando os passos de desenvolvimento do agente').closest('li')).toHaveClass('waiting')
  })
})

describe('ExecutionChecklistPanel', () => {
  beforeEach(() => {
    state.data = null
    state.calls = []
  })

  it('nao renderiza nada quando a execucao nao tem checklist', () => {
    const { container } = render(<ExecutionChecklistPanel executionId="e1" live />)

    expect(container).toBeEmptyDOMElement()
    expect(state.calls.at(-1)).toEqual({ id: 'e1', live: true })
  })

  it('renderiza o checklist da execucao', () => {
    state.data = checklist()

    render(<ExecutionChecklistPanel executionId="e1" live={false} />)

    expect(screen.getByTestId('execution-checklist')).toBeInTheDocument()
    expect(state.calls.at(-1)).toEqual({ id: 'e1', live: false })
  })
})
