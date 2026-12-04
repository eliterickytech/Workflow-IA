import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import type { ExecutionPlannedStepDto, ExecutionStepRunDto } from '../../types/api'
import { StepRunTimeline } from './StepRunTimeline'
import { areStepRunsComplete, createStepSequence, executionStageProgress } from './stepSequence'

const planned: ExecutionPlannedStepDto[] = [
  { order: 4, agentName: 'ExpertDeveloper', requiresApproval: true },
  { order: 5, agentName: 'ProductOwnerFinal', requiresApproval: true },
]
const failed: ExecutionStepRunDto = {
  id: 'failed-run', agentName: 'ExpertDeveloper', stepOrder: 4,
  startedAt: '2026-11-02T14:13:03Z', endedAt: '2026-11-02T14:13:11Z',
  failed: true, durationSeconds: 8, retries: 0, tokensUsed: 0, costUsd: 0,
}

describe('sequência das etapas da execução', () => {
  afterEach(cleanup)

  it('exibe etapas 1 e 2 do plano e o erro mesmo sem resumo do agente', () => {
    render(<StepRunTimeline stepRuns={[failed]} plannedSteps={planned} status="Failed" failureReason="CLI codex não encontrada" />)
    expect(screen.getByText('1 de 2')).toBeInTheDocument()
    expect(screen.getByText('2 de 2')).toBeInTheDocument()
    expect(screen.getByText('ProductOwnerFinal')).toBeInTheDocument()
    expect(screen.getByText(/Não iniciada/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: /Etapa 1 de 2.*ExpertDeveloper/ }))
    expect(screen.getByRole('alert')).toHaveTextContent('CLI codex não encontrada')
    expect(screen.getAllByTitle('Identificador no histórico: 4').some(element => element.textContent === '1 de 2')).toBe(true)
    expect(failed.stepOrder).toBe(4)
    expect(planned.map(step => step.order)).toEqual([4, 5])
  })

  it('mostra todas as etapas pendentes antes da primeira tentativa', () => {
    render(<StepRunTimeline stepRuns={[]} plannedSteps={planned} status="Pending" />)
    expect(screen.getByText('1 de 2')).toBeInTheDocument()
    expect(screen.getByText('2 de 2')).toBeInTheDocument()
    expect(screen.getAllByText(/Pendente — aguardando/)).toHaveLength(2)
    expect(screen.queryByText('Nenhuma etapa registrada ainda.')).not.toBeInTheDocument()
  })

  it('retentativas não acrescentam etapas nem mudam sua posição', () => {
    const sequence = createStepSequence(planned, [failed, { ...failed, id: 'retry' }])
    expect(sequence.orders).toEqual([4, 5])
    expect(sequence.label(4)).toBe('1 de 2')
    expect(sequence.label(5)).toBe('2 de 2')
  })

  it('conta etapas executadas mesmo com retorno ao desenvolvedor e separa as chamadas sem falha', () => {
    const plan = [...planned, { order: 6, agentName: 'CodeReviewer', requiresApproval: true }]
    const runs = [failed, { ...failed, id: 'review', agentName: 'CodeReviewer', stepOrder: 6, failed: false }]
    expect(executionStageProgress(createStepSequence(plan, runs), runs)).toEqual({ total: 3, executed: 2, completed: 1 })
    runs.push({ ...failed, id: 'retry' })
    expect(executionStageProgress(createStepSequence(plan, runs), runs).executed).toBe(2)
  })

  it('marca as chamadas encerradas sem mostrar custo ou marcar etapas nao iniciadas', () => {
    render(<StepRunTimeline stepRuns={[{ ...failed, failed: false, tokensUsed: 186085, costUsd: 0.5 }]}
      plannedSteps={planned} status="Running" />)
    expect(screen.getByRole('checkbox', { name: 'ExpertDeveloper: execução concluída' })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: 'ProductOwnerFinal: execução concluída' })).not.toBeChecked()
    expect(screen.getAllByRole('checkbox').every(box => box.hasAttribute('disabled'))).toBe(true)
    expect(screen.getByText('186k')).toBeInTheDocument()
    expect(screen.queryByText(/\$0\.5000/)).not.toBeInTheDocument()
  })

  it.each([{ failed: true }, { failed: false, isSkipped: true }])('nao marca falha ou salto como concluido: %j', flags => {
    render(<StepRunTimeline stepRuns={[{ ...failed, ...flags }]} plannedSteps={planned} status="Failed" />)
    expect(screen.getByRole('checkbox', { name: 'ExpertDeveloper: execução concluída' })).not.toBeChecked()
  })

  it('usa a ultima tentativa para marcar a etapa e calcular o progresso', () => {
    const recovered = { ...failed, id: 'recovered', failed: false, startedAt: '2026-11-02T14:15:00Z', endedAt: '2026-11-02T14:16:00Z' }
    expect(areStepRunsComplete([failed, recovered])).toBe(true)
    expect(areStepRunsComplete([recovered, { ...recovered, id: 'running', startedAt: '2026-11-02T14:17:00Z', endedAt: null }])).toBe(false)
    render(<StepRunTimeline stepRuns={[failed, recovered]} plannedSteps={[{ ...planned[0], agentName: 'Desenvolvimento' }]} />)
    expect(screen.getByRole('checkbox', { name: 'Desenvolvimento: execução concluída' })).toBeChecked()
  })

  it('preserva etapas fracionadas distintas e associa suas subetapas', () => {
    const sequence = createStepSequence([
      { order: 3.5, agentName: 'Branches', requiresApproval: false },
      { order: 3.6, agentName: 'Validação', requiresApproval: false },
    ], [{ stepOrder: 3.51 }, { stepOrder: 3.61 }])
    expect(sequence.orders).toEqual([3.5, 3.6])
    expect(sequence.label(3.51)).toBe('1 de 2')
    expect(sequence.label(3.61)).toBe('2 de 2')
  })

  it('sem plano, numera somente o histórico conhecido sem inventar um total', () => {
    const sequence = createStepSequence([], [{ stepOrder: 4 }, { stepOrder: 7 }])
    expect(sequence.label(4)).toBe('1')
    expect(sequence.label(7)).toBe('2')
  })
})
