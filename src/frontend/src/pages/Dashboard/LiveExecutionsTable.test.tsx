import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { DashboardExecutionDetailDto, ExecutionSummaryDto } from '../../types/api'
import { LiveExecutionsTable } from './LiveExecutionsTable'

const state = vi.hoisted(() => ({
  detail: { data: undefined as unknown, isLoading: false, isError: false },
  requested: [] as (string | null)[],
  items: [] as ExecutionSummaryDto[],
  total: 0,
  totalPages: 1,
  pages: [] as number[],
}))

vi.mock('../../hooks/useDashboard', () => ({
  useDashboardExecutionDetail: (id: string | null) => {
    state.requested.push(id)
    return state.detail
  },
  usePeriodExecutions: (_range: unknown, page: number) => {
    state.pages.push(page)
    return { data: { items: state.items, total: state.total, page, pageSize: 10, totalPages: state.totalPages }, isFetching: false }
  },
}))

function execution(overrides: Partial<ExecutionSummaryDto> = {}): ExecutionSummaryDto {
  return {
    id: 'a1b2c3d4-0000-0000-0000-000000000000',
    issue: 'DRHOPERACAO-691',
    issueTitle: '[Hotfix] Ajuste do lote',
    activityName: 'DRHOPERACAO-691 - [Hotfix] Ajuste do lote',
    workflowName: 'sdd-simple',
    status: 'Running',
    startedAt: new Date(Date.now() - 5 * 60_000).toISOString(),
    duration: '00:05:00',
    currentStepAgentId: 'ExpertDeveloper',
    currentStepOrder: 3,
    stepsDone: 2,
    stepsTotal: 4,
    totalTokens: 120_000,
    totalCostUsd: 1.5,
    ownerUserId: 'u-1',
    ownerName: 'Ana Souza',
    ownerSquad: 'Squad Alpha',
    ...overrides,
  } as ExecutionSummaryDto
}

function detail(overrides: Partial<DashboardExecutionDetailDto> = {}): DashboardExecutionDetailDto {
  return {
    executionId: 'a1b2c3d4-0000-0000-0000-000000000000',
    issue: 'DRHOPERACAO-691 · [Hotfix] Ajuste do lote',
    issueKey: 'DRHOPERACAO-691',
    issueTitle: '[Hotfix] Ajuste do lote',
    workflowName: 'sdd-simple',
    status: 'Running',
    startedAt: '2026-10-11T13:05:00Z',
    completedAt: null,
    userId: 'u-1',
    userName: 'Ana Souza',
    squad: 'Squad Alpha',
    agentMs: 15 * 60_000,
    hookTotalMs: 210_000,
    hookTotalCount: 3,
    hooks: [
      { hookName: 'check_workspace', count: 2, totalMs: 180_000 },
      { hookName: 'session_context', count: 1, totalMs: 30_000 },
    ],
    ...overrides,
  }
}

describe('LiveExecutionsTable', () => {
  it('volta para a primeira pagina ao trocar o periodo', async () => {
    state.total = 20
    state.totalPages = 2
    const { rerender } = render(<LiveExecutionsTable range={{ from: '2026-11-18' }} connected onOpenExec={() => {}} />)
    await userEvent.setup().click(screen.getByRole('button', { name: 'Próxima página' }))
    expect(state.pages.at(-1)).toBe(2)

    rerender(<LiveExecutionsTable range={{ from: '2026-11-19' }} connected onOpenExec={() => {}} />)

    expect(state.pages.at(-1)).toBe(1)
    expect(screen.getByRole('button', { name: 'Página anterior' })).toBeDisabled()
  })

  beforeEach(() => {
    state.detail = { data: undefined, isLoading: false, isError: false }
    state.requested = []
    state.items = [execution()]
    state.total = 1
    state.totalPages = 1
    state.pages = []
  })

  it('lista cada ISSUE do periodo com usuario, squad, inicio, termino e status', () => {
    state.items = [execution({ status: 'Completed', statusName: 'Concluida', startedAt: '2026-10-11T13:05:00Z', completedAt: '2026-10-11T14:20:00Z' })]
    render(<LiveExecutionsTable range={{}} connected onOpenExec={() => {}} />)

    const row = screen.getByText(/DRHOPERACAO-691 · \[Hotfix\] Ajuste do lote/).closest('tr')!
    expect(within(row).getByText('Ana Souza')).toBeInTheDocument()
    expect(within(row).getByText('Squad Alpha')).toBeInTheDocument()
    expect(within(row).getByText('Concluida')).toBeInTheDocument()
    expect(within(row).getAllByText(/11\/10\/2026/)).toHaveLength(2)
    expect(screen.getAllByRole('columnheader').map((h) => h.textContent)).toEqual(
      ['ISSUE', 'Usuário', 'Squad', 'Data de início', 'Data de término', 'Status', 'Ações'])
  })

  it('em andamento mostra o termino vazio', () => {
    render(<LiveExecutionsTable range={{}} connected onOpenExec={() => {}} />)

    const row = screen.getByText(/DRHOPERACAO-691 · /).closest('tr')!
    expect(within(row).getByText('—')).toBeInTheDocument()
  })

  it('pagina no servidor e mostra o total do filtro', async () => {
    state.total = 25
    state.totalPages = 3
    render(<LiveExecutionsTable range={{ from: '2026-10-01' }} connected onOpenExec={() => {}} />)

    expect(screen.getByText('· 25 issues · qualquer status')).toBeInTheDocument()
    expect(screen.getByText('Mostrando 1 de 25')).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Próxima página' }))

    expect(state.pages.at(-1)).toBe(2)
  })
  it('sem titulo, mostra so a chave da ISSUE', () => {
    state.items = [execution({ issueTitle: null, activityName: null })]
    render(<LiveExecutionsTable range={{}} connected onOpenExec={() => {}} />)

    const link = screen.getByText(/DRHOPERACAO-691/)
    expect(link.textContent?.trim()).toBe('DRHOPERACAO-691')
  })

  it('sem ISSUE alguma, identifica a execucao pelo inicio do id', () => {
    state.items = [execution({ issue: null, issueTitle: null, activityName: null, ownerName: null, ownerSquad: null })]
    render(
      <LiveExecutionsTable range={{}} connected onOpenExec={() => {}} />,
    )

    const row = screen.getByText(/a1b2c3d4/).closest('tr')!
    expect(within(row).getAllByText('—').length).toBeGreaterThanOrEqual(2)
  })

  it('clicar na ISSUE abre o drawer no proprio painel, sem ir para a tela de execucoes', async () => {
    state.detail = { data: detail(), isLoading: false, isError: false }
    const onOpenExec = vi.fn()
    render(<LiveExecutionsTable range={{}} connected onOpenExec={onOpenExec} />)

    await userEvent.setup().click(screen.getByText(/DRHOPERACAO-691 · /))

    expect(onOpenExec).not.toHaveBeenCalled()
    expect(screen.getByText('Squad do usuário')).toBeInTheDocument()
  })

  it('Visualizar abre o drawer com ISSUE, workflow, datas, usuario, squad e hooks', async () => {
    state.detail = { data: detail(), isLoading: false, isError: false }
    const onOpenExec = vi.fn()
    render(<LiveExecutionsTable range={{}} connected onOpenExec={onOpenExec} />)

    await userEvent.setup().click(screen.getByRole('button', { name: /Visualizar/ }))

    expect(state.requested).toContain('a1b2c3d4-0000-0000-0000-000000000000')
    expect(screen.getByText('Detalhe da atividade')).toBeInTheDocument()
    expect(screen.getByText('Nome da Issue')).toBeInTheDocument()
    expect(screen.getByText('Iniciado em')).toBeInTheDocument()
    expect(screen.getByText('em andamento')).toBeInTheDocument()
    expect(screen.getByText('Usuário que executou a ISSUE')).toBeInTheDocument()
    expect(screen.getByText('Squad do usuário')).toBeInTheDocument()

    const hookRow = screen.getByText('check_workspace').closest('tr')!
    expect(within(hookRow).getByText('2')).toBeInTheDocument()
    expect(within(hookRow).getByText('3,00 min')).toBeInTheDocument()

    const totalRow = screen.getByText('Total').closest('tr')!
    expect(within(totalRow).getByText('3')).toBeInTheDocument()
    expect(within(totalRow).getByText('3,50 min')).toBeInTheDocument()
  })

  it('drawer de execucao concluida mostra a data de fim e fecha pelo X', async () => {
    state.detail = { data: detail({ completedAt: '2026-10-11T14:20:00Z', hooks: [], hookTotalCount: 0, hookTotalMs: 0 }), isLoading: false, isError: false }
    const user = userEvent.setup()
    render(<LiveExecutionsTable range={{}} connected onOpenExec={() => {}} />)

    await user.click(screen.getByRole('button', { name: /Visualizar/ }))

    expect(screen.queryByText('em andamento')).not.toBeInTheDocument()
    expect(screen.getByText('Nenhum hook disparado nesta execução.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Fechar' }))
    expect(screen.queryByText('Detalhe da atividade')).not.toBeInTheDocument()
  })

  it('avisa quando o periodo nao tem atividade e quando o tempo real caiu', () => {
    state.items = []
    state.total = 0
    render(<LiveExecutionsTable range={{}} connected={false} onOpenExec={() => {}} />)

    expect(screen.getByText('Nenhuma atividade no período.')).toBeInTheDocument()
    expect(screen.getByText(/reconectando/)).toBeInTheDocument()
  })
})
