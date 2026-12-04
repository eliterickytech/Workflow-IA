import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import type { FolderSourceDto, KnowledgeHealthDto } from '../../types/api'
import { RagFoldersPage } from './RagFoldersPage'

const data = vi.hoisted(() => ({
  folders: [
    { id: '1', path: 'docs\\', category: 'general_docs', description: 'Guias', recursive: true, extensions: ['.md'], createdAt: '2026-01-01T00:00:00Z' },
    { id: '2', path: '.ai/_shared/instructions', category: 'agent_instructions', description: null, recursive: false, extensions: ['.md'], createdAt: '2026-01-01T00:00:00Z' },
  ] as FolderSourceDto[],
  health: {
    sourceCoverage: [
      { name: 'docs', category: 'general_docs', indexedFiles: 9, eligibleFiles: 10, pct: 90 },
      { name: '.ai/_shared/instructions', category: 'agent_instructions', indexedFiles: 1, eligibleFiles: 10, pct: 10 },
    ],
  } as unknown as KnowledgeHealthDto,
}))

vi.mock('../../hooks/useKnowledgeAdmin', () => ({
  laneColor: () => 'var(--blue)',
  useFolderSources: () => ({ data: data.folders, isLoading: false, isError: false, isFetching: false }),
  useKnowledgeHealth: () => ({ data: data.health, isLoading: false }),
}))

const renderPage = () => render(<MemoryRouter><RagFoldersPage /></MemoryRouter>)

describe('RagFoldersPage', () => {
  it('KPIs cruzam as pastas com a cobertura real da Saúde do Índice', () => {
    renderPage()

    expect(screen.getByText('Arquivos indexados').parentElement).toHaveTextContent('10de 20 arquivos elegíveis')
    expect(screen.getByText('Cobertura', { selector: '.stat-kicker' }).parentElement).toHaveTextContent('50%')
    expect(screen.getByText('Precisam de atenção').parentElement).toHaveTextContent('1')
  })

  it('o chip de categoria filtra a tabela e os KPIs', async () => {
    renderPage()

    const chips = screen.getByRole('group', { name: 'Filtrar por categoria' })
    await userEvent.setup().click(within(chips).getByRole('button', { name: /general_docs/ }))

    expect(screen.getByText('docs\\')).toBeInTheDocument()
    expect(screen.queryByText('.ai/_shared/instructions')).not.toBeInTheDocument()
    expect(screen.getByText('Cobertura', { selector: '.stat-kicker' }).parentElement).toHaveTextContent('90%')
  })

  it('a busca filtra por pasta ou descrição', async () => {
    renderPage()

    await userEvent.setup().type(screen.getByRole('textbox', { name: 'Buscar pasta' }), 'guias')

    expect(screen.getByText('docs\\')).toBeInTheDocument()
    expect(screen.queryByText('.ai/_shared/instructions')).not.toBeInTheDocument()
  })
})
