import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { RagDocumentsPageDto } from '../../types/api'
import { RagDocumentsPage } from './RagDocumentsPage'

const state = vi.hoisted(() => ({
  page: undefined as RagDocumentsPageDto | undefined,
  calls: [] as Array<[string | null, string, number, number]>,
}))

vi.mock('../../hooks/useKnowledgeAdmin', () => ({
  laneColor: () => 'var(--blue)',
  useRagDocuments: (category: string | null, search: string, page: number, pageSize: number) => {
    state.calls.push([category, search, page, pageSize])
    return { data: state.page, isLoading: false, isError: false, isFetching: false }
  },
  useRagDocument: () => ({ data: undefined, isLoading: false, isError: false }),
}))

function renderAt(url = '/rag_documents') {
  return render(
    <MemoryRouter initialEntries={[url]}>
      <RagDocumentsPage />
    </MemoryRouter>,
  )
}

const lastCall = () => state.calls[state.calls.length - 1]

describe('RagDocumentsPage', () => {
  beforeEach(() => {
    state.calls = []
    state.page = {
      items: [
        { source: 'docs/a.md', category: 'general_docs', module: null, topic: null, chunks: 3, totalLength: 1200, lastIndexedAt: '2026-10-01T10:00:00Z' },
      ],
      total: 60,
      categories: [
        { category: 'business_rules', count: 40 },
        { category: 'general_docs', count: 20 },
      ],
    }
  })

  it('o combo de categoria lista as categorias reais com a contagem', () => {
    renderAt()

    const combo = screen.getByRole('combobox', { name: 'Filtrar por categoria' })
    expect(within(combo).getAllByRole('option').map((o) => o.textContent))
      .toEqual(['Todas as categorias (60)', 'business_rules (40)', 'general_docs (20)'])
    expect(combo).toHaveValue('')
  })

  it('escolher categoria filtra no servidor, volta à página 1 e combina com a busca', async () => {
    const user = userEvent.setup()
    renderAt()

    await user.click(screen.getByRole('button', { name: /Próximo/ }))
    expect(lastCall()).toEqual([null, '', 2, 25])

    await user.selectOptions(screen.getByRole('combobox', { name: 'Filtrar por categoria' }), 'general_docs')
    expect(lastCall()).toEqual(['general_docs', '', 1, 25])

    await user.type(screen.getByRole('textbox', { name: 'Buscar por arquivo' }), 'a.md')
    expect(lastCall()).toEqual(['general_docs', 'a.md', 1, 25])
  })

  it('a categoria da URL vem selecionada, mesmo sem arquivo no escopo', () => {
    renderAt('/rag_documents?category=ai_config')

    const combo = screen.getByRole('combobox', { name: 'Filtrar por categoria' })
    expect(combo).toHaveValue('ai_config')
    expect(within(combo).getByRole('option', { name: 'ai_config (0)' })).toBeInTheDocument()
    expect(lastCall()[0]).toBe('ai_config')
  })

  it('KPIs saem das categorias e do total filtrado', () => {
    renderAt()

    expect(screen.getByText('Arquivos indexados', { selector: '.stat-kicker' }).parentElement).toHaveTextContent('60')
    expect(screen.getByText('Maior categoria').parentElement).toHaveTextContent('40business_rules')
  })
})
