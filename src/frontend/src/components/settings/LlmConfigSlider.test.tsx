import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { LlmConfigSlider } from './LlmConfigSlider'
import type { LlmRow } from './LlmProvidersModule'

const state = vi.hoisted(() => ({ save: vi.fn() }))
vi.mock('../../hooks/useUserSettings', () => ({
  useUpdateMySettings: () => ({ mutateAsync: state.save, isPending: false }),
  useSetDefaultLlmProvider: () => ({ mutateAsync: vi.fn(), isPending: false }),
}))
vi.mock('../../hooks/useLlmProviders', () => ({ useReprobeLlmCli: () => ({ mutateAsync: vi.fn() }) }))
vi.mock('../feedback/Feedback', () => ({ useToast: () => ({ success: vi.fn(), error: vi.fn() }) }))
vi.mock('../cli/CliTerminal', () => ({ CliTerminal: () => null }))
const row: LlmRow = { id: 'gpt', displayName: 'GPT', cliTool: 'codex', cliInstalled: true,
  authenticated: true, inProfile: true, hasApiToken: true, isDefault: true }

describe('LlmConfigSlider: preferencia de geracao', () => {
  beforeEach(() => state.save.mockReset().mockResolvedValue({}))

  it.each(['api', 'cli'] as const)('salva %s sem reenviar ou apagar o token', async (channel) => {
    render(<LlmConfigSlider row={row} onClose={vi.fn()} onChanged={vi.fn()} />)
    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Como gerar as respostas das consultas'), channel)
    await user.click(screen.getByRole('button', { name: 'Salvar preferencia' }))
    expect(state.save).toHaveBeenCalledExactlyOnceWith({ llmProviders: [{ llmProviderId: 'gpt', preferredChannel: channel }] })
  })

  it('carrega CLI salva mesmo com API key cadastrada', () => {
    render(<LlmConfigSlider row={{ ...row, preferredChannel: 'cli' }} onClose={vi.fn()} onChanged={vi.fn()} />)
    expect(screen.getByLabelText('Como gerar as respostas das consultas')).toHaveValue('cli')
    expect(state.save).not.toHaveBeenCalled()
  })
})
