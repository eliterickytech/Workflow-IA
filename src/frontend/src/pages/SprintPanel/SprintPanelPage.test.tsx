import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../lib/api'
import { SprintPanelPage } from './SprintPanelPage'

vi.mock('react-apexcharts', () => ({ default: () => <div data-testid="apex-gauge" /> }))

const navigate = vi.hoisted(() => vi.fn())
vi.mock('react-router-dom', () => ({ useNavigate: () => navigate }))
vi.mock('../../hooks/useActivities', () => ({
  useMyProjects: () => ({ data: [{ projectId: 'project-1' }] }),
}))

const TEAMS = [{ key: 'operacoes', name: 'Operações' }, { key: 'performance', name: 'Performance' }]

describe('SprintPanelPage', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    navigate.mockReset()
  })

  it('mostra data e link da codificacao que comprova a entrega no filtro Eu', async () => {
    vi.spyOn(api, 'get').mockImplementation(async (url) => ({ data: url.endsWith('/teams') ? TEAMS : url.endsWith('/sprints') ? [] : {
      period: { sprintName: null, startDate: null, endDate: null, businessDaysElapsed: 0, businessDaysTotal: 0 },
      committed: { issueCount: 1, estimatedDays: 1 }, buckets: [], inProgress: { issueCount: 0, estimatedDays: 0 },
      pace: { completedPercent: 100, elapsedPercent: 0, health: 'onTrack', completedPercentByDays: 100 },
      coverage: { issuesWithoutEstimate: 0 }, unmappedStatuses: [], rework: [{
        key: 'BUG-1', summary: 'Defeito associado', originKey: 'ABC-1', originLinkType: 'Subtarefa',
        qaName: 'Analista QA', reportedAt: '2026-09-11T12:00:00Z', status: 'Aberto', estimatedDays: 3,
        url: 'https://jira.example/browse/BUG-1', originUrl: 'https://jira.example/browse/ABC-1',
      }],
      reworkTally: { issueCount: 1, estimatedDays: 3 }, fetchedAt: '2026-10-13T12:00:00Z',
      issues: [{ key: 'ABC-1', url: 'https://jira.example/browse/ABC-1', summary: 'Entrega', status: 'Teste de Aceitação Concluído',
        bucket: 'done', assigneeName: 'QA', addedAfterSprintStart: null,
        developmentEvidence: { sourceKey: 'ABC-2', completedAt: '2026-09-10T15:00:00-03:00', reason: 'Codificacao encerrada' } }, ...Array.from({ length: 10 }, (_, n) => ({ key: `PAGE-${n + 1}`, summary: `Issue paginada ${n + 1}`, status: 'Concluído', bucket: 'done' }))],
    } }))
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><SprintPanelPage /></QueryClientProvider>)
    await userEvent.setup().click(screen.getByRole('button', { name: 'Eu' }))
    expect(await screen.findByRole('columnheader', { name: 'Conclusão do desenvolvimento' })).toBeInTheDocument()
    expect(screen.getByText('10/09/2026')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'ABC-2' })).toHaveAttribute('href', 'https://jira.example/browse/ABC-2')
    expect(screen.queryByText('Retrabalho nas suas entregas')).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Dias' })).not.toBeInTheDocument()
    expect(screen.getByText('Página 1 de 2 · 11 issues')).toBeInTheDocument()
    expect(screen.queryByText('PAGE-10')).not.toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Próxima' }))
    expect(screen.getByText('PAGE-10')).toBeInTheDocument()
    expect(screen.queryByText('ABC-1')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Próxima' })).toBeDisabled()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Time' }))
    expect(await screen.findByText('Página 1 de 2 · 11 issues')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Anterior' })).toBeDisabled()
    await userEvent.setup().selectOptions(screen.getByRole('combobox', { name: 'Status das issues' }), 'Teste de Aceitação Concluído')
    expect(screen.getByText('Página 1 de 1 · 1 issues')).toBeInTheDocument()
    expect(screen.queryByText('PAGE-1')).not.toBeInTheDocument()
    expect(screen.getByText('ABC-1')).toBeInTheDocument()
    client.clear()
  })

  it.each([
    'Tracker Jira nao configurado. Cadastre host e token em Configuracao pessoal.',
    'O token do Jira expirou ou foi recusado. Atualize o token em Configuracao pessoal.',
  ])('orienta corrigir a credencial sem mandar ao login: %s', async (message) => {
    vi.spyOn(api, 'get').mockImplementation(async (url) => {
      if (url.endsWith('/teams')) return { data: TEAMS }
      if (url.endsWith('/sprints')) return { data: [] }
      throw { response: { status: 424, data: { code: 'TRACKER_TOKEN_EXPIRED', message } } }
    })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><SprintPanelPage /></QueryClientProvider>)

    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Entrar novamente' })).not.toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Configuração pessoal' }))
    expect(navigate).toHaveBeenCalledWith('/settings/personal')
    client.clear()
  })

  it('filtra pelo time escolhido no combobox e recarrega as sprints do time', async () => {
    const get = vi.spyOn(api, 'get').mockImplementation(async (url) => {
      if (url.endsWith('/teams')) return { data: TEAMS }
      if (url.endsWith('/sprints')) return { data: [] }
      return new Promise(() => {})
    })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><SprintPanelPage /></QueryClientProvider>)

    const combo = await screen.findByRole('combobox', { name: 'Time' })
    expect(await screen.findByRole('option', { name: 'Operações' })).toBeInTheDocument()
    await userEvent.setup().selectOptions(combo, 'performance')

    const params = (path: string) => get.mock.calls.filter(([url]) => url === path)
      .map(([, config]) => (config as { params: { team?: string } }).params.team)
    expect(params('/api/sprint-panel')).toEqual(expect.arrayContaining(['operacoes', 'performance']))
    expect(params('/api/sprint-panel/sprints')).toEqual(expect.arrayContaining(['operacoes', 'performance']))
    client.clear()
  })

  it('mostra o Desenvolvedor da issue no carregamento e completa pelo historico so quem nao tem', async () => {
    vi.spyOn(api, 'get').mockImplementation(async (url) => ({ data: url.endsWith('/teams') ? TEAMS : url.endsWith('/sprints') ? []
      : url.endsWith('/issue-history') ? { 'ABC-2': { previousAssignee: 'Ana Historico', daysInStatus: 1 }, 'ABC-1': { previousAssignee: 'Nao usar', daysInStatus: 1 } } : {
      period: { sprintName: null, startDate: null, endDate: null, businessDaysElapsed: 0, businessDaysTotal: 0 },
      committed: { issueCount: 3, estimatedDays: 0 }, buckets: [], inProgress: { issueCount: 0, estimatedDays: 0 },
      pace: { completedPercent: 0, elapsedPercent: 0, health: 'onTrack', completedPercentByDays: 0 },
      coverage: { issuesWithoutEstimate: 0 }, unmappedStatuses: [], rework: [],
      reworkTally: { issueCount: 0, estimatedDays: 0 }, fetchedAt: '2026-10-13T12:00:00Z',
      issues: [
        { key: 'ABC-1', url: null, summary: 'Com desenvolvedor', status: 'Concluído', bucket: 'done', assigneeName: 'Taila Aparecida Rodrigues', addedAfterSprintStart: null, developerName: 'Pedro Rafael da Cruz Almeida' },
        { key: 'ABC-2', url: null, summary: 'Sem desenvolvedor', status: 'Concluído', bucket: 'done', assigneeName: 'QA', addedAfterSprintStart: null, developerName: null },
        { key: 'ABC-3', url: null, summary: 'Sem nada', status: 'Concluído', bucket: 'done', assigneeName: null, addedAfterSprintStart: null },
      ],
    } }))
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><SprintPanelPage /></QueryClientProvider>)

    expect(await screen.findByRole('columnheader', { name: 'Desenvolvedor' })).toBeInTheDocument()
    const developerCell = (key: string) => screen.getByText(key).closest('tr')!.querySelectorAll('td')[4]
    expect(developerCell('ABC-1')).toHaveTextContent('Pedro Rafael da Cruz Almeida')
    expect(developerCell('ABC-2')).toHaveTextContent('—')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Carregar histórico' }))
    expect(await screen.findByText('Ana Historico')).toBeInTheDocument()
    expect(developerCell('ABC-1')).toHaveTextContent('Pedro Rafael da Cruz Almeida')
    expect(developerCell('ABC-3')).toHaveTextContent('—')
    client.clear()
  })
})
