import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { LlmProviderCliStatusDto, LlmProviderDto } from '../../types/api'
import { LlmProvidersModule } from './LlmProvidersModule'

const state = vi.hoisted(() => ({
  status: { data: [] as LlmProviderCliStatusDto[], isLoading: false, isError: false },
  catalog: { data: [] as LlmProviderDto[] },
  mutate: vi.fn(),
  success: vi.fn(),
  error: vi.fn(),
  catalogProject: vi.fn(),
  statusProject: vi.fn(),
  settingsProject: vi.fn(),
}))

vi.mock('../../hooks/useLlmProviders', () => ({
  useLlmCliStatus: (projectId?: string) => { state.statusProject(projectId); return state.status },
  useLlmProviders: (projectId?: string) => { state.catalogProject(projectId); return state.catalog },
}))
vi.mock('../../hooks/useUserSettings', () => ({
  useUpdateMySettings: (projectId?: string) => { state.settingsProject(projectId); return { mutateAsync: state.mutate, isPending: false } },
}))
vi.mock('../feedback/Feedback', () => ({
  useConfirm: () => vi.fn(),
  useToast: () => ({ success: state.success, error: state.error }),
}))
vi.mock('./LlmConfigSlider', () => ({
  LlmConfigSlider: ({ row }: { row: { displayName: string } }) => <div>Configurar {row.displayName}</div>,
}))

const kiroStatus: LlmProviderCliStatusDto = {
  providerId: 'kiro-id', name: 'kiro', displayName: 'Kiro', cliTool: 'kiro',
  installed: true, authenticated: null, isDefault: false, hasApiToken: false,
}
const claudeStatus: LlmProviderCliStatusDto = {
  ...kiroStatus, providerId: 'claude-id', name: 'anthropic', displayName: 'Claude', cliTool: 'claude',
}

function renderModule(canEnableProviders = true, onProviderEnabled = vi.fn().mockResolvedValue(undefined)) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <LlmProvidersModule projectId="project-selected" canEnableProviders={canEnableProviders} onProviderEnabled={onProviderEnabled} />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return { onProviderEnabled }
}

describe('LlmProvidersModule: novos provedores do catalogo', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    state.status = { data: [claudeStatus], isLoading: false, isError: false }
    state.catalog = { data: [
      { id: 'claude-id', name: 'anthropic', displayName: 'Claude', models: [] },
      { id: 'kiro-id', name: 'kiro', displayName: 'Kiro', models: [] },
    ] }
    state.mutate.mockReset().mockResolvedValue(undefined)
  })

  it('habilita Kiro somente por acao explicita, no projeto selecionado, e abre sua configuracao', async () => {
    state.mutate.mockImplementation(async () => { state.status.data = [claudeStatus, kiroStatus] })
    const { onProviderEnabled } = renderModule()
    const user = userEvent.setup()
    expect(state.mutate).not.toHaveBeenCalled()
    const selection = screen.getByRole('combobox', { name: 'Provedor LLM para habilitar' })
    expect(selection.querySelector('option[value="claude-id"]')).toBeNull()
    await user.selectOptions(selection, 'kiro-id')
    await user.click(screen.getByRole('button', { name: 'Habilitar provedor' }))
    await waitFor(() => expect(onProviderEnabled).toHaveBeenCalledOnce())
    expect(state.mutate).toHaveBeenCalledExactlyOnceWith({ llmProviders: [{ llmProviderId: 'kiro-id', ensure: true }] })
    expect(state.catalogProject).toHaveBeenCalledWith('project-selected')
    expect(state.statusProject).toHaveBeenCalledWith('project-selected')
    expect(state.settingsProject).toHaveBeenCalledWith('project-selected')
    expect(await screen.findByText('Configurar Kiro')).toBeInTheDocument()
  })

  it('preserva a escolha e informa a falha quando a habilitacao e recusada', async () => {
    state.mutate.mockRejectedValue(new Error('Esta LLM ainda nao foi liberada para voce.'))
    const { onProviderEnabled } = renderModule()
    const user = userEvent.setup()
    const selection = screen.getByRole('combobox', { name: 'Provedor LLM para habilitar' })
    await user.selectOptions(selection, 'kiro-id')
    await user.click(screen.getByRole('button', { name: 'Habilitar provedor' }))
    await waitFor(() => expect(state.error).toHaveBeenCalledWith('Esta LLM ainda nao foi liberada para voce.'))
    expect(selection).toHaveValue('kiro-id')
    expect(onProviderEnabled).not.toHaveBeenCalled()
    expect(screen.queryByText('Configurar Kiro')).not.toBeInTheDocument()
  })

  it('perfil restrito configura Kiro ja liberado e nao recebe acao de auto-concessao', async () => {
    state.status.data = [kiroStatus]
    renderModule(false)
    expect(screen.queryByRole('combobox', { name: 'Provedor LLM para habilitar' })).not.toBeInTheDocument()
    expect(screen.getByText(/solicite a liberacao a um administrador/)).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Configurar' }))
    expect(screen.getByText('Configurar Kiro')).toBeInTheDocument()
    expect(state.mutate).not.toHaveBeenCalled()
  })
})
