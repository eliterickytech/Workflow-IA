import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { McpServersPage } from './McpServersPage'

const { create } = vi.hoisted(() => ({ create: vi.fn().mockResolvedValue({ id: 'new-server' }) }))
vi.mock('../../lib/auth', () => ({ useAuth: () => ({ isAdmin: true }) }))
vi.mock('../../components/feedback/Feedback', () => ({ useConfirm: () => vi.fn(), useToast: () => ({ success: vi.fn(), error: vi.fn() }) }))
vi.mock('../../hooks/useMcpServers', () => {
  const mutation = () => ({ mutate: vi.fn(), mutateAsync: vi.fn(), isPending: false })
  return {
    useMcpServers: () => ({ data: [], isLoading: false, isFetching: false, isError: false }),
    useMcpImplementations: () => ({ data: [{ key: 'azure-devops', command: '{ORCHESTRATOR_NATIVE}:azure-devops', transport: 'StreamableHttp', serverUrl: '/mcp' }] }),
    useCreateMcpServer: () => ({ ...mutation(), mutateAsync: create }),
    useUpdateMcpServer: mutation, useActivateMcpServer: mutation, useDeactivateMcpServer: mutation,
    useAddMcpTool: mutation, useRemoveMcpTool: mutation, useSetMcpToolEnabled: mutation,
  }
})

describe('cadastro MCP nativo', () => {
  it('salva somente implementacao publicada pela API, sem comando ou endpoint externo', async () => {
    const { container } = render(<McpServersPage />)
    fireEvent.click(screen.getByRole('button', { name: /Novo servidor/ }))
    fireEvent.change(screen.getByPlaceholderText('Ex.: jira'), { target: { value: 'azure-devops-equipe' } })
    const implementation = screen.getByText('azure-devops', { selector: 'option' }).parentElement!
    fireEvent.change(implementation, { target: { value: 'azure-devops' } })
    const endpoint = container.querySelector<HTMLInputElement>('input[value="/mcp"]')!
    expect(endpoint).toHaveAttribute('readonly')
    expect(screen.queryByRole('option', { name: 'stdio' })).not.toBeInTheDocument()
    expect(screen.queryByText('Comando')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Salvar' }))
    await waitFor(() => expect(create).toHaveBeenCalledWith(expect.objectContaining({
      transport: 'StreamableHttp', serverUrl: '/mcp', command: '{ORCHESTRATOR_NATIVE}:azure-devops', args: [],
    })))
  })
})
