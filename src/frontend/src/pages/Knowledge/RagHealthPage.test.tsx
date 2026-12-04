import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import type { KnowledgeHealthDto } from '../../types/api'
import { RagHealthPage } from './RagHealthPage'

const mocks = vi.hoisted(() => ({
  health: {
    totalDocuments: 47612,
    totalFolderSources: 3,
    lastIndexedAt: '2026-10-01T10:00:00Z',
    indexedFiles: 30,
    eligibleFiles: 40,
    coveragePct: 75,
    retrievedDistinct: 12,
    usagePct: 40,
    hitRatePct: null,
    queryCount: 0,
    embeddingDims: 1024,
    totalSources: 3,
    sourceCoverage: [
      { name: 'docs', category: 'general_docs', indexedFiles: 20, eligibleFiles: 20, pct: 100 },
      { name: 'data/out', category: 'activity-outputs', indexedFiles: 10, eligibleFiles: 15, pct: 66.7 },
      { name: 'business', category: 'business_rules', indexedFiles: 0, eligibleFiles: 5, pct: 0 },
    ],
    topDocuments: [],
  } as KnowledgeHealthDto,
  reindex: { mutate: vi.fn(), isPending: false },
}))

vi.mock('../../hooks/useKnowledgeAdmin', () => ({
  laneColor: () => 'var(--blue)',
  useKnowledgeHealth: () => ({ data: mocks.health, isLoading: false, isError: false }),
  useReindexAll: () => mocks.reindex,
}))
vi.mock('../../components/feedback/Feedback', () => ({
  useConfirm: () => () => Promise.resolve(true),
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}))

const renderPage = () => render(<MemoryRouter><RagHealthPage /></MemoryRouter>)

describe('RagHealthPage', () => {
  it('KPIs e alerta saem dos dados do índice', () => {
    renderPage()

    expect(screen.getByText('Cobertura de indexação').parentElement).toHaveTextContent('75%')
    expect(screen.getByText('Hit rate das buscas').parentElement).toHaveTextContent('—')
    expect(screen.getByText('Volume indexado').parentElement).toHaveTextContent('47,6k')
    expect(screen.getByText(/1 fonte precisa de atenção/)).toBeInTheDocument()
  })

  it('os chips filtram a cobertura por fonte', async () => {
    renderPage()

    const chips = screen.getByRole('group', { name: 'Filtrar por cobertura' })
    await userEvent.setup().click(within(chips).getByRole('button', { name: /Completas/ }))

    const table = screen.getByRole('table')
    expect(within(table).getByText('docs')).toBeInTheDocument()
    expect(within(table).queryByText('data/out')).not.toBeInTheDocument()
    expect(within(table).queryByText('business')).not.toBeInTheDocument()
  })

  it('reindexar pede confirmação e dispara a mutação', async () => {
    renderPage()

    await userEvent.setup().click(screen.getByRole('button', { name: /Reindexar tudo/ }))

    await waitFor(() => expect(mocks.reindex.mutate).toHaveBeenCalledTimes(1))
  })
})
