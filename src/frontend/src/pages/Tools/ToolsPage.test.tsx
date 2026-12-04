import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ToolDto, ToolInvokersDto } from '../../types/api'
import { ToolsPage } from './ToolsPage'

function tool(overrides: Partial<ToolDto> = {}): ToolDto {
  return {
    id: 't-1',
    name: 'jira_get_issue',
    displayName: 'Buscar issue do Jira',
    content: 'Busca uma issue do Jira pela chave.',
    whenToUse: 'Ao começar a trabalhar numa ISSUE.',
    example: 'issueKey = DRHCALCORC-3901',
    createdBy: 'u',
    isActive: true,
    createdAt: '2026-10-01T00:00:00Z',
    updatedAt: '2026-10-01T00:00:00Z',
    serverName: 'orchestrator',
    usedBy: { agents: [], skills: [], workflows: [] },
    ...overrides,
  }
}

const state = vi.hoisted(() => ({ tools: [] as ToolDto[], invokers: undefined as ToolInvokersDto | undefined }))

vi.mock('../../hooks/useTools', () => ({
  useTools: () => ({ data: state.tools, isFetching: false, isLoading: false, isError: false }),
  useToolInvokers: () => ({ data: state.invokers, isLoading: false, isError: false }),
  useCreateTool: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useUpdateTool: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDeleteTool: () => ({ mutateAsync: vi.fn(), isPending: false }),
}))
vi.mock('../../components/feedback/Feedback', () => ({
  useConfirm: () => vi.fn(),
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}))

describe('ToolsPage', () => {
  beforeEach(() => {
    state.invokers = { toolId: 't-1', toolName: 'jira_get_issue', serverName: 'orchestrator', windowDays: 30, totalCalls: 0, truncated: false, invokers: [], source: 'audit:mcp tool call' }
    state.tools = [
      tool({
        usedBy: {
          agents: [{ id: 'a-1', name: 'ProductOwner', displayName: 'Product Owner', direct: false, viaSkills: ['jira-connector'] }],
          skills: [{ id: 's-1', name: 'jira-connector', displayName: 'Jira', link: 'mcp' }],
          workflows: [{ id: 'w-1', name: 'sdd-simple', agents: ['ProductOwner'] }],
        },
      }),
      tool({ id: 't-2', name: 'create_diagram', displayName: 'Criar diagrama draw.io', serverName: 'drawio', whenToUse: '', example: '' }),
      tool({ id: 't-3', name: 'legacy_tool', displayName: 'legacy_tool', serverName: null, content: '' }),
    ]
  })

  it('oferece um combo de servidor MCP e filtra a tabela', async () => {
    render(<ToolsPage />)

    const combo = screen.getByRole('combobox', { name: 'Servidor MCP' })
    expect(within(combo).getAllByRole('option').map((o) => o.textContent?.trim()))
      .toEqual(['Todos os servidores', 'drawio', 'orchestrator', 'Sem servidor'])

    await userEvent.setup().selectOptions(combo, 'drawio')

    expect(screen.getByText('Criar diagrama draw.io')).toBeInTheDocument()
    expect(screen.queryByText('Buscar issue do Jira')).not.toBeInTheDocument()
  })

  it('o visualizar (olho) mostra o que faz, quando, exemplo e por quem é utilizado', async () => {
    render(<ToolsPage />)

    await userEvent.setup().click(screen.getByRole('button', { name: 'Visualizar a tool jira_get_issue' }))

    expect(screen.getByText('O que faz')).toBeInTheDocument()
    expect(screen.getByText('Ao começar a trabalhar numa ISSUE.')).toBeInTheDocument()
    expect(screen.getByText('issueKey = DRHCALCORC-3901')).toBeInTheDocument()
    expect(screen.getByText('Por quem é utilizado')).toBeInTheDocument()
    expect(screen.getByText(/pela skill jira-connector/)).toBeInTheDocument()
    expect(screen.getByText(/vínculo MCP da skill/)).toBeInTheDocument()
    expect(screen.getByText('sdd-simple')).toBeInTheDocument()
  })

  it('tool sem uso e sem guia avisa no visualizador', async () => {
    render(<ToolsPage />)

    await userEvent.setup().click(screen.getByRole('button', { name: 'Visualizar a tool create_diagram' }))

    expect(screen.getAllByText('Não cadastrado. Edite a tool para preencher.')).toHaveLength(2)
    expect(screen.getByText('Nenhum agente, skill ou workflow usa esta tool no escopo atual.')).toBeInTheDocument()
    expect(screen.getByText('Nenhuma chamada pelo gateway MCP nos últimos 30 dias.')).toBeInTheDocument()
  })

  it('não tem mais o ícone de informação ao lado do nome', () => {
    render(<ToolsPage />)

    expect(screen.queryByRole('button', { name: /Informações da tool/ })).not.toBeInTheDocument()
  })

  it('o visualizar mostra quem está invocando a tool (auditoria do gateway)', async () => {
    state.invokers = {
      toolId: 't-1',
      toolName: 'jira_get_issue',
      serverName: 'orchestrator',
      windowDays: 30,
      totalCalls: 5,
      truncated: false,
      source: 'audit:mcp tool call',
      invokers: [{ actorUserId: 'u-1', actorEmail: 'ana@totvs.com.br', calls: 5, failures: 1, lastCallAt: '2026-10-09T18:28:40Z', gatewayTools: ['orchestrator__jira_get_issue'] }],
    }
    render(<ToolsPage />)

    await userEvent.setup().click(screen.getByRole('button', { name: 'Visualizar a tool jira_get_issue' }))

    expect(screen.getByText('Quem está invocando')).toBeInTheDocument()
    expect(screen.getByText('ana@totvs.com.br')).toBeInTheDocument()
    expect(screen.getByText(/5 chamadas nos últimos 30 dias/)).toBeInTheDocument()
    expect(screen.getByText(/1 com falha/)).toBeInTheDocument()
    expect(screen.getByText('orchestrator__jira_get_issue')).toBeInTheDocument()
  })
})
