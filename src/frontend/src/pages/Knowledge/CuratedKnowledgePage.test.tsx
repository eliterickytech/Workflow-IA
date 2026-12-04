import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { CuratedKnowledgePage } from './CuratedKnowledgePage'

const state = vi.hoisted(() => ({ admin: true, save: vi.fn() }))
vi.mock('../../lib/auth', () => ({ useAuth: () => ({ isAdmin: state.admin, isGlobalAdmin: false }) }))
vi.mock('../../hooks/useCuratedKnowledge', () => ({
  useKnowledgeItems: () => ({ data: [
    { id: 'one', title: 'Reprocessar importação', objective: 'Recuperar o lote', steps: ['Validar lote', 'Executar reprocessamento'], tags: ['lote'], sourceIssue: 'RIC-282', isActive: true },
    { id: 'two', title: 'Procedimento antigo', steps: ['Passo antigo'], tags: [], isActive: false },
  ] }),
  useSaveKnowledge: () => ({ mutateAsync: state.save, isPending: false }),
}))

describe('CuratedKnowledgePage', () => {
  beforeEach(() => { state.admin = true; state.save.mockReset().mockResolvedValue({}) })
  it('filtra arquivados e apresenta os passos no detalhe', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter><CuratedKnowledgePage kind="playbooks" /></MemoryRouter>)
    expect(screen.queryByText('Procedimento antigo')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Visualizar Reprocessar importação' }))
    expect(screen.getByText('Validar lote')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Fechar' }))
    await user.selectOptions(screen.getByRole('combobox', { name: 'Situação' }), 'archived')
    expect(screen.getByText('Procedimento antigo')).toBeInTheDocument()
    expect(screen.queryByText('Reprocessar importação')).not.toBeInTheDocument()
  })
  it('envia passos ordenados e etiquetas sem espacos ao cadastrar', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter><CuratedKnowledgePage kind="playbooks" /></MemoryRouter>)
    await user.click(screen.getByRole('button', { name: 'Novo cadastro' }))
    await user.type(screen.getByLabelText('Título'), 'Validar lote')
    await user.type(screen.getByLabelText(/Passos \(um por linha/), 'Consultar lote\nConferir resultado')
    await user.type(screen.getByLabelText(/Etiquetas \(/), 'lote, testes')
    await user.click(screen.getByRole('button', { name: 'Salvar' }))
    expect(state.save).toHaveBeenCalledWith({ id: undefined, payload: expect.objectContaining({ title: 'Validar lote', steps: ['Consultar lote', 'Conferir resultado'], tags: ['lote', 'testes'] }) })
  })
  it('leitor pode visualizar mas nao cadastrar ou editar', () => {
    state.admin = false
    render(<MemoryRouter><CuratedKnowledgePage kind="playbooks" /></MemoryRouter>)
    expect(screen.queryByRole('button', { name: 'Novo cadastro' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Editar/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Visualizar Reprocessar importação' })).toBeInTheDocument()
  })
})
