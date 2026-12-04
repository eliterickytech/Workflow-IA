import { render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, useLocation } from 'react-router-dom'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ActivityDto, LlmProviderDto, LlmProviderReadinessDto } from '../../types/api'
import { LaunchCliModal } from './LaunchCliModal'

const state = vi.hoisted(() => ({
  providers: [] as LlmProviderDto[],
  readiness: [] as LlmProviderReadinessDto[],
  defaultId: null as string | null,
  settingsLoading: false,
  execute: vi.fn(),
  updateTargets: vi.fn(),
  firstAgent: 'ExpertDeveloper',
}))

vi.mock('../../hooks/useActivities', () => ({
  useExecuteActivity: () => ({ mutateAsync: state.execute, isPending: false }),
  useSubProjects: () => ({ data: [{ id: 'worker', name: 'Worker-Products', isActive: true }, { id: 'management', name: 'Management', isActive: true }], isLoading: false }),
  useUpdateActivitySubProjects: () => ({ mutateAsync: state.updateTargets, isPending: false }),
}))
vi.mock('../../hooks/useWorkflows', () => ({
  useWorkflow: () => ({ data: { steps: [{ order: 4, agentName: state.firstAgent }] }, isLoading: false, isError: false }),
}))
vi.mock('../../hooks/useLlmProviders', async (orig) => ({
  ...(await orig<typeof import('../../hooks/useLlmProviders')>()),
  useLlmProviders: () => ({ data: state.providers }),
  useLlmProviderReadiness: () => ({ data: state.readiness, refetch: vi.fn() }),
}))
vi.mock('../../hooks/useUserSettings', () => ({
  useMySettings: () => ({
    data: state.settingsLoading ? undefined : { defaultLlmProviderId: state.defaultId },
    isLoading: state.settingsLoading,
  }),
}))
vi.mock('../../components/cli/CliTerminal', () => ({ CliTerminal: () => null }))

const provider = (id: string, displayName: string) =>
  ({ id, name: id, displayName, icon: null }) as unknown as LlmProviderDto

const ready = (providerId: string, apiKeyReady = true): LlmProviderReadinessDto => ({
  providerId, name: providerId, displayName: providerId, apiKeyReady,
  cliInstalled: false, cliAuthenticated: null, channel: apiKeyReady ? 'ApiKey' : 'None',
})

const activity = { id: 'a1', code: 'RIC-1', title: 'Titulo', projectName: 'Projeto', subProjectIds: ['worker'] } as ActivityDto

const renderModal = () =>
  render(<MemoryRouter><LaunchCliModal activity={activity} onClose={vi.fn()} /></MemoryRouter>)

const pick = (name: string) => screen.getByText(name).closest('button') as HTMLElement

describe('LaunchCliModal', () => {
  it('executa por API sem exigir CLI instalada', async () => {
    const user = userEvent.setup()
    renderModal()
    expect(screen.getByRole('button', { name: /API Key/ })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: /Sessao CLI/ })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: /Executar no servidor/ }))
    expect(state.execute).toHaveBeenCalledWith(expect.objectContaining({ executionRouteMode: 'api', executionChannel: 'Local' }))
  })

  it('mantem CLI como escolha inicial quando ambos estao prontos e permite escolher API', async () => {
    state.readiness[0] = { ...ready('openai'), cliInstalled: true, cliAuthenticated: true }
    const user = userEvent.setup()
    renderModal()
    expect(screen.getByRole('button', { name: /Sessao CLI/ })).toHaveAttribute('aria-pressed', 'true')
    await user.click(screen.getByRole('button', { name: /API Key/ }))
    await user.click(screen.getByRole('button', { name: /Executar no servidor/ }))
    expect(state.execute).toHaveBeenCalledWith(expect.objectContaining({ executionRouteMode: 'api' }))
  })

  it('executa CLI sem token de API', async () => {
    state.readiness[0] = { ...ready('openai', false), cliInstalled: true, cliAuthenticated: true }
    const user = userEvent.setup()
    renderModal()
    expect(screen.getByRole('button', { name: /API Key/ })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: /Executar no servidor/ }))
    expect(state.execute).toHaveBeenCalledWith(expect.objectContaining({ executionRouteMode: 'cli' }))
  })

  it('distingue Local pronto de Remoto nao configurado', async () => {
    state.readiness[0].executionChannels = [
      { channel: 'Local', ready: true, configured: true, authentication: 'VerifiedLogin', executor: 'host', capabilities: ['headless-v3'], detail: 'CLI local' },
      { channel: 'Remote', ready: false, configured: false, authentication: 'Unverified', capabilities: [], detail: 'Configurar executor remoto' },
    ]
    renderModal()
    expect(await screen.findByRole('button', { name: 'Local · Disponivel' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'Remoto · Pendente de configuracao' })).toBeDisabled()
  })
  it('pede destino antes de executar desenvolvimento sem subprojeto', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter><LaunchCliModal activity={{ ...activity, subProjectIds: [] }} onClose={vi.fn()} /></MemoryRouter>)
    expect(screen.getByRole('button', { name: /Executar no servidor/ })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Management' })).toHaveAttribute('aria-pressed', 'false')
    await user.click(screen.getByRole('button', { name: 'Worker-Products' }))
    await user.click(screen.getByRole('button', { name: /Executar no servidor/ }))
    expect(state.updateTargets).toHaveBeenCalledWith({ id: 'a1', subProjectIds: ['worker'] })
    expect(state.execute).toHaveBeenCalledTimes(1)
    expect(state.updateTargets.mock.invocationCallOrder[0]).toBeLessThan(state.execute.mock.invocationCallOrder[0])
  })

  it('mantem atividades de analise sem exigir repositorio', () => {
    state.firstAgent = 'ProductOwner'
    render(<MemoryRouter><LaunchCliModal activity={{ ...activity, subProjectIds: [] }} onClose={vi.fn()} /></MemoryRouter>)
    expect(screen.getByRole('button', { name: /Executar no servidor/ })).toBeEnabled()
  })
  it.each(['Completed', 'Cancelled'])('impede disparo quando a atividade fica %s com o modal aberto', async status => {
    const user = userEvent.setup()
    const { rerender } = render(<MemoryRouter><LaunchCliModal activity={activity} onClose={vi.fn()} /></MemoryRouter>)
    expect(await screen.findByRole('button', { name: /Executar no servidor/ })).toBeEnabled()
    rerender(<MemoryRouter><LaunchCliModal activity={{ ...activity, lastExecutionStatus: status }} onClose={vi.fn()} /></MemoryRouter>)
    const button = screen.getByRole('button', { name: /Executar no servidor/ })
    expect(button).toBeDisabled()
    await user.click(button)
    expect(state.execute).not.toHaveBeenCalled()
  })
  beforeEach(() => {
    state.providers = [provider('openai', 'GPT'), provider('anthropic', 'Claude'), provider('gemini', 'Gemini')]
    state.readiness = [ready('openai'), ready('anthropic'), ready('gemini')]
    state.defaultId = null
    state.settingsLoading = false
    state.execute.mockReset().mockResolvedValue({ id: 'e1' })
    state.updateTargets.mockReset().mockResolvedValue({})
    state.firstAgent = 'ExpertDeveloper'
  })

  it('pre-seleciona a LLM padrao da configuracao pessoal', () => {
    state.defaultId = 'anthropic'
    renderModal()
    expect(pick('Claude')).toHaveClass('on')
    expect(pick('GPT')).not.toHaveClass('on')
  })

  it('sem padrao cadastrado, seleciona o primeiro provider usavel', () => {
    renderModal()
    expect(pick('GPT')).toHaveClass('on')
  })

  it('ignora o padrao quando ele nao esta usavel', () => {
    state.defaultId = 'anthropic'
    state.readiness = [ready('openai'), ready('anthropic', false), ready('gemini')]
    renderModal()
    expect(pick('GPT')).toHaveClass('on')
  })

  it('nao seleciona nada enquanto as configuracoes carregam', () => {
    state.settingsLoading = true
    renderModal()
    expect(pick('GPT')).not.toHaveClass('on')
    expect(screen.getByRole('button', { name: /Executar no servidor/ })).toBeDisabled()
  })

  it('mostra so Fechar e Executar no servidor no rodape', () => {
    renderModal()
    expect(screen.queryByRole('button', { name: /Rodar no Portal/ })).not.toBeInTheDocument()
    expect(screen.queryByText(/Rodar no Portal/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Fechar' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Executar no servidor/ })).toBeEnabled()
  })

  it('entra na tela ao vivo depois de iniciar a execucao', async () => {
    const user = userEvent.setup()
    function Location() { return <output data-testid="launch-location">{useLocation().pathname}</output> }
    render(<MemoryRouter initialEntries={['/activities']}><LaunchCliModal activity={activity} onClose={vi.fn()} /><Location /></MemoryRouter>)
    await user.click(screen.getByRole('button', { name: /Executar no servidor/ }))
    expect(state.execute).toHaveBeenCalledWith(expect.objectContaining({ id: 'a1' }))
    await waitFor(() => expect(screen.getByTestId('launch-location')).toHaveTextContent('/activities/a1/live'))
  })
})
