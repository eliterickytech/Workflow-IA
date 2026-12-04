import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ActivityDto } from '../../types/api'
import { FeedbackProvider } from '../../components/feedback/Feedback'
import { ActivitiesPage } from './ActivitiesPage'

const state = vi.hoisted(() => ({ items: [] as ActivityDto[], cancel: vi.fn() }))

vi.mock('../../lib/auth', () => ({ useAuth: () => ({ isGlobalAdmin: false }) }))
vi.mock('../../hooks/useCatalogSync', () => ({ useCatalogSyncStatus: () => ({ data: { families: [] }, refetch: vi.fn().mockResolvedValue({ data: { families: [] } }) }) }))
vi.mock('../../hooks/useActivities', () => ({
  useActivities: () => ({ data: { items: state.items, total: state.items.length, page: 1, pageSize: 10, totalPages: 1 }, isFetching: false, isLoading: false }),
  useActivitiesSummary: () => ({ data: undefined }),
  useCancelActivityExecution: () => ({ mutateAsync: state.cancel, isPending: false }),
}))
vi.mock('./CreateActivityModal', () => ({ CreateActivityModal: ({ onCreated }: { onCreated: (id: string) => void }) => <button onClick={() => onCreated('new-activity')}>Confirmar atividade criada</button> }))
vi.mock('./SyncPendingModal', () => ({ SyncPendingModal: () => null }))
vi.mock('./LaunchCliModal', () => ({ LaunchCliModal: () => null }))

function activity(code: string, overrides: Partial<ActivityDto> = {}): ActivityDto {
  return {
    id: code, code, title: 'Titulo', description: '', sprint: 'S1', workflowId: 'w', projectId: 'p',
    subProjectIds: [], isActive: true, createdAt: '2026-10-01T12:00:00Z', createdBy: 'ricardo',
    ...overrides,
  }
}

const renderPage = () => render(<FeedbackProvider><MemoryRouter><ActivitiesPage /></MemoryRouter></FeedbackProvider>)

const row = (code: string) => screen.getByText(code).closest('tr') as HTMLElement

describe('ActivitiesPage - coluna Tokens', () => {
  beforeEach(() => {
    state.items = [
      activity('SEM-1', { executionCount: 0, totalTokens: 0 }),
      activity('MED-1', { executionCount: 2, totalTokens: 12_000, totalCostUsd: 0.5, costReported: true }),
      activity('NM-1', { executionCount: 1, totalTokens: 0, tokensNotMeasuredSteps: 3, totalCostUsd: 0, costReported: false }),
      activity('PAR-1', { executionCount: 1, totalTokens: 4_000, tokensNotMeasuredSteps: 1, tokensEstimatedSteps: 1, totalCostUsd: 0.1, costReported: false }),
    ]
  })

  it.each(['titulo', 'Abrir atividade'])('abre uma atividade finalizada ao vivo pelo atalho %s', async entry => {
    const user = userEvent.setup()
    state.items = [activity('FINAL-1', { lastExecutionId: 'e1', lastExecutionStatus: 'Completed', lastExecutionCompletedAt: '2026-11-04T00:00:00Z' })]
    function Location() { return <output data-testid="activity-location">{useLocation().pathname}</output> }
    render(<FeedbackProvider><MemoryRouter><ActivitiesPage /><Location /></MemoryRouter></FeedbackProvider>)
    await user.click(entry === 'titulo' ? screen.getByText('FINAL-1') : screen.getByRole('button', { name: entry }))
    expect(screen.getByTestId('activity-location')).toHaveTextContent('/activities/FINAL-1/live')
  })

  it('abre a tela ao vivo ao cadastrar uma atividade', async () => {
    const user = userEvent.setup()
    function Location() { return <output data-testid="activity-location">{useLocation().pathname}</output> }
    render(<FeedbackProvider><MemoryRouter><ActivitiesPage /><Location /></MemoryRouter></FeedbackProvider>)
    await user.click(screen.getByRole('button', { name: /Nova atividade/i }))
    await user.click(await screen.findByRole('button', { name: 'Confirmar atividade criada' }))
    expect(screen.getByTestId('activity-location')).toHaveTextContent('/activities/new-activity/live')
  })

  it('mostra somente tokens com estimativa e consumo parcial por atividade', () => {
    renderPage()
    expect(screen.getByRole('columnheader', { name: 'Tokens' })).toBeInTheDocument()

    expect(within(row('SEM-1')).getByTitle('Sem execução')).toHaveTextContent('—')

    expect(within(row('MED-1')).getByText('12k')).toBeInTheDocument()
    expect(within(row('MED-1')).queryByText('$0.5000')).not.toBeInTheDocument()

    expect(within(row('NM-1')).getByText('não medido')).toBeInTheDocument()
    expect(within(row('NM-1')).queryByText('0')).not.toBeInTheDocument()

    const partial = within(row('PAR-1'))
    expect(partial.getByText('~4k')).toBeInTheDocument()
    expect(partial.getByText('parcial')).toBeInTheDocument()
    expect(partial.queryByText(/\$0\.1000\+/)).not.toBeInTheDocument()
  })
})

describe('ActivitiesPage - cancelar atividade', () => {
  beforeEach(() => {
    state.cancel = vi.fn().mockResolvedValue({})
    state.items = [
      activity('RUN-1', { lastExecutionId: 'exec-1', lastExecutionStatus: 'Running' }),
      activity('DONE-1', { lastExecutionId: 'exec-2', lastExecutionStatus: 'Completed' }),
      activity('NEW-1'),
    ]
  })

  it('so habilita o cancelamento com execucao em aberto', () => {
    renderPage()
    expect(within(row('RUN-1')).getByRole('button', { name: 'Cancelar RUN-1' })).toBeEnabled()
    expect(within(row('DONE-1')).getByRole('button', { name: 'Cancelar DONE-1' })).toBeDisabled()
    expect(within(row('NEW-1')).getByRole('button', { name: 'Cancelar NEW-1' })).toBeDisabled()
  })

  it.each(['Completed', 'Cancelled'])('desabilita executar na lista para atividade %s', status => {
    state.items = [activity('CLOSED-1', { lastExecutionId: 'exec-closed', lastExecutionStatus: status })]
    renderPage()
    expect(within(row('CLOSED-1')).getByRole('button', { name: 'Executar agora (abrir CLI)' })).toBeDisabled()
    expect(within(row('CLOSED-1')).getByRole('button', { name: 'Abrir atividade' })).toBeEnabled()
  })

  it('pede confirmacao e cancela a execucao em aberto da atividade', async () => {
    const user = userEvent.setup()
    renderPage()
    await user.click(within(row('RUN-1')).getByRole('button', { name: 'Cancelar RUN-1' }))
    expect(state.cancel).not.toHaveBeenCalled()
    await user.click(await screen.findByRole('button', { name: 'Cancelar atividade' }))
    expect(state.cancel).toHaveBeenCalledWith(expect.objectContaining({ executionId: 'exec-1' }))
  })
})
