import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ExecutionMemoriesPage } from './ExecutionMemoriesPage'

const state = vi.hoisted(() => ({ admin: true, mutate: vi.fn() }))
const summary = {
  id: 'memory-1', executionId: 'run-1', issue: 'RIC-282', workflowName: 'Workflow básico', agents: ['Dev'],
  activityName: 'Sincronização', humanApproved: false, discarded: false, hasFailure: false,
  buildSucceeded: true, testsSucceeded: true, confidence: 0.8, createdAt: '2026-10-12T12:00:00Z',
}
vi.mock('../../lib/auth', () => ({ useAuth: () => ({ isAdmin: state.admin, isGlobalAdmin: false }) }))
vi.mock('../../hooks/useCuratedKnowledge', () => ({
  useExecutionMemories: () => ({ data: [summary] }),
  useExecutionMemory: () => ({ data: { summary, title: 'Memória da sincronização', content: 'Resultado conferido', changedFiles: ['src/App.tsx'] } }),
  useCurateMemory: () => ({ mutate: state.mutate }),
}))

describe('ExecutionMemoriesPage', () => {
  beforeEach(() => { state.admin = true; state.mutate.mockReset() })
  it('abre a origem e permite ao administrador descartar a memoria selecionada', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter><ExecutionMemoriesPage /></MemoryRouter>)
    await user.click(screen.getByRole('button', { name: 'Visualizar RIC-282' }))
    expect(screen.getByRole('link', { name: 'Ver execução de RIC-282' })).toHaveAttribute('href', '/executions/run-1')
    expect(screen.getByText('Resultado conferido')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Descartar' }))
    expect(state.mutate).toHaveBeenCalledWith({ id: 'memory-1', action: 'discard' })
  })
  it('leitor nao recebe acoes administrativas no detalhe', async () => {
    state.admin = false
    const user = userEvent.setup()
    render(<MemoryRouter><ExecutionMemoriesPage /></MemoryRouter>)
    await user.click(screen.getByRole('button', { name: 'Visualizar RIC-282' }))
    expect(screen.queryByRole('button', { name: 'Descartar' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Validar memória' })).not.toBeInTheDocument()
  })
})
