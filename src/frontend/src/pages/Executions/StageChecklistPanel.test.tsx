import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import type { ExecutionChecklistDto, StageChecklistDto } from '../../types/api'
import { StepRunTimeline } from './StepRunTimeline'
import { StageChecklistPanel } from './StageChecklistPanel'

it('separa criterios e tarefas do backend e frontend, inclusive CA compartilhado', () => {
  const makeStage = (order: number, agentName: string, repo: string, title: string): StageChecklistDto => ({
    stepOrder: order, agentName, checkedCount: 0, planRegistered: true,
    planPath: `plans/${order}-${agentName}/plan.md`, repositoryName: repo,
    items: [{ id: 'acceptance-plan', title: 'Planejamento', checked: false, notApplicable: false, systemOnly: false }],
    developmentItems: [
      { id: 'ac-3', kind: 'Criterion', title: 'Jornada compartilhada', order: 1, checked: false, isFixed: false },
      { id: 'task-1', criterionId: 'ac-3', kind: 'Task', title, order: 2, checked: repo === 'API', isFixed: false },
    ],
  })
  render(<>
    <StageChecklistPanel stage={makeStage(4, 'ExpertDeveloper', 'API', 'Implementar endpoint')} />
    <StageChecklistPanel stage={makeStage(5, 'FrontendSpecialist', 'UI', 'Consumir endpoint na tela')} />
  </>)
  const backend = within(screen.getByRole('region', { name: 'Checklist de ExpertDeveloper' }))
  const frontend = within(screen.getByRole('region', { name: 'Checklist de FrontendSpecialist' }))
  expect(backend.getByText('Implementar endpoint')).toBeInTheDocument()
  expect(backend.queryByText('Consumir endpoint na tela')).not.toBeInTheDocument()
  expect(frontend.getByText('Consumir endpoint na tela')).toBeInTheDocument()
  expect(frontend.queryByText('Implementar endpoint')).not.toBeInTheDocument()
  expect(backend.getByText(/plans\/4-ExpertDeveloper/)).toBeInTheDocument()
  expect(frontend.getByText(/plans\/5-FrontendSpecialist/)).toBeInTheDocument()
})

it('plano vazio do frontend nao herda criterios globais do backend', () => {
  const stage: StageChecklistDto = { stepOrder: 5, agentName: 'FrontendSpecialist', checkedCount: 0,
    items: [], developmentItems: [], planPath: 'plans/5-FrontendSpecialist/plan.md', planRegistered: false }
  render(<StageChecklistPanel stage={stage} developmentItems={[
    { id: 'ac-1', kind: 'Criterion', title: 'CA exclusivo backend', order: 1, checked: false, isFixed: false },
  ]} />)
  expect(screen.queryByText('CA exclusivo backend')).not.toBeInTheDocument()
  expect(screen.getByText(/Aguardando os critérios e tarefas deste agente/)).toBeInTheDocument()
})

const stages: StageChecklistDto[] = ['ExpertDeveloper', 'CodeReviewer', 'ProductOwnerFinal'].map((agentName, index) => ({
  agentName, stepOrder: index + 4, checkedCount: index === 0 ? 1 : 0,
  items: Array.from({ length: index === 0 ? 6 : 3 }, (_, item) => ({
    id: `item-${item}`, title: `${agentName}: tarefa ${item + 1}`, checked: index === 0 && item === 0,
    evidence: index === 0 && item === 0 ? 'Branch conferida com a base' : null,
    notApplicable: false, systemOnly: index === 2 && item === 2,
  })),
}))
const checklist: ExecutionChecklistDto = {
  executionId: 'e1', issue: 'DRH-1', criteriaSource: 'Issue', isComplete: false,
  pendingCount: 11, updatedAt: '', items: [], stages,
}

describe('checklists dentro das etapas', () => {
  afterEach(cleanup)
  it('inicia itens nao avaliados como pendentes nas tres etapas, preservando o sucesso registrado', () => {
    render(<StepRunTimeline stepRuns={[]} status="Pending" checklist={checklist}
      plannedSteps={stages.map(s => ({ order: s.stepOrder, agentName: s.agentName, requiresApproval: true }))} />)
    expect(screen.getByText('1 de 3')).toBeInTheDocument()
    for (const stage of stages) {
      const panel = screen.getByRole('region', { name: `Checklist de ${stage.agentName}` })
      expect(within(panel).getAllByRole('listitem')).toHaveLength(stage.items.length)
      expect(within(panel).getByText(`${stage.checkedCount}/${stage.items.length}`)).toBeInTheDocument()
    }
    expect(screen.getByRole('img', { name: 'Atendido' })).toHaveClass('met')
    expect(screen.getAllByRole('img', { name: 'Pendente' })).toHaveLength(11)
    expect(screen.getAllByRole('img', { name: 'Pendente' })[0]).toHaveClass('pending')
    expect(screen.queryByRole('img', { name: 'Não atendido' })).not.toBeInTheDocument()
    expect(screen.queryByText('Checklist obrigatório')).not.toBeInTheDocument()
  })

  it('exibe X vermelho somente para erro explicito e nao para uma etapa ou execucao com falha', () => {
    const stage: StageChecklistDto = { ...stages[0], items: [
      { ...stages[0].items[0], status: 'Succeeded' },
      { ...stages[0].items[1], status: 'Failed', evidence: 'Nao foi possivel criar o PR' },
      { ...stages[0].items[2], status: 'Pending' },
    ] }
    render(<StageChecklistPanel stage={stage} />)
    expect(screen.getByRole('img', { name: 'Atendido' })).toHaveClass('met')
    expect(screen.getByRole('img', { name: 'Não atendido' })).toHaveClass('unmet')
    expect(screen.getByRole('img', { name: 'Pendente' })).toHaveClass('pending')
    expect(screen.getByText('Nao foi possivel criar o PR')).toBeInTheDocument()
    expect(screen.getByText('Aguardando avaliação do agente.')).toBeInTheDocument()
    expect(screen.getByText('1/3')).toBeInTheDocument()
  })

  it('abre o historico apenas pelo titulo do agente e usa o mesmo formato para os tres', () => {
    const runs = stages.map((s, index) => ({ id: `run-${index}`, stepOrder: s.stepOrder, agentName: s.agentName,
      startedAt: '2026-11-03T03:00:00Z', endedAt: '2026-11-03T03:01:00Z',
      outputSummary: `Relato privado de ${s.agentName}`, durationSeconds: 60, retries: 0, tokensUsed: 0, costUsd: 0 }))
    render(<StepRunTimeline stepRuns={runs} checklist={checklist}
      plannedSteps={stages.map(s => ({ order: s.stepOrder, agentName: s.agentName, requiresApproval: true }))} />)
    stages.forEach((stage, index) => {
      expect(screen.queryByText(`Relato privado de ${stage.agentName}`)).not.toBeInTheDocument()
      const button = screen.getByRole('button', { name: `Etapa ${index + 1} de 3 — ${stage.agentName}` })
      fireEvent.click(button)
      expect(screen.getByRole('region', { name: `Histórico de ${stage.agentName}` })).toHaveTextContent(`Relato privado de ${stage.agentName}`)
      fireEvent.click(button)
      expect(screen.queryByRole('region', { name: `Histórico de ${stage.agentName}` })).not.toBeInTheDocument()
    })
  })

  it('planejamento mostra somente criterios, sem duplicar as tarefas tecnicas', () => {
    const stage = { ...stages[0], items: [{ ...stages[0].items[0], id: 'acceptance-plan' }] }
    render(<StageChecklistPanel stage={stage} developmentItems={[
      { id: 'ac-1', kind: 'Criterion', title: 'Exportacao completa', order: 100, isFixed: false, checked: false },
      { id: 'step-1', kind: 'Step', title: 'Preparar branch hotfix e Mongo', order: 140, isFixed: false, checked: true },
    ]} />)
    expect(screen.getByText('Critérios de aceite (0/1) · plan.md')).toBeInTheDocument()
    expect(screen.getByText('Exportacao completa')).toBeInTheDocument()
    expect(screen.getByRole('img', { name: 'Pendente' })).toHaveClass('pending')
    expect(screen.queryByText('Preparar branch hotfix e Mongo')).not.toBeInTheDocument()
  })
})
