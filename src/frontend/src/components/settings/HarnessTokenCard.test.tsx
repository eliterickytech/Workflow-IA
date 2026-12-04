import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { AxiosError, AxiosHeaders } from 'axios'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { HarnessTokenCard } from './HarnessTokenCard'

const state = vi.hoisted(() => ({
  status: { data: undefined as unknown, error: null as unknown, isLoading: false },
  generate: vi.fn(),
  revoke: vi.fn(),
  confirm: vi.fn(),
}))

vi.mock('../../hooks/useHarnessToken', () => ({
  useHarnessTokenStatus: () => state.status,
  useGenerateHarnessToken: () => ({ mutateAsync: state.generate, isPending: false }),
  useRevokeHarnessToken: () => ({ mutateAsync: state.revoke, isPending: false }),
}))
vi.mock('../feedback/Feedback', () => ({
  useConfirm: () => state.confirm,
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}))

function unauthorized() {
  return new AxiosError('401', '401', undefined, undefined, {
    status: 401, statusText: '', data: {}, headers: {}, config: { headers: new AxiosHeaders() },
  })
}

function renderCard() {
  return render(<MemoryRouter><HarnessTokenCard /></MemoryRouter>)
}

describe('HarnessTokenCard', () => {
  beforeEach(() => {
    state.generate.mockReset().mockResolvedValue({})
    state.revoke.mockReset().mockResolvedValue({})
    state.confirm.mockReset().mockResolvedValue(true)
    state.status = { data: undefined, error: null, isLoading: false }
  })

  it('sem login real, manda entrar em vez de oferecer gerar', () => {
    state.status = { data: undefined, error: unauthorized(), isLoading: false }
    renderCard()

    expect(screen.getByText('Entre com o seu usuário para gerar')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Entrar/ })).toHaveAttribute('href', '/login')
    expect(screen.queryByRole('button', { name: /Gerar/ })).not.toBeInTheDocument()
  })

  it('sem token, gera direto sem pedir confirmacao', async () => {
    state.status = { data: { projectId: 'p', email: 'r@folha', hasToken: false }, error: null, isLoading: false }
    renderCard()

    await userEvent.setup().click(screen.getByRole('button', { name: /Gerar/ }))

    expect(state.confirm).not.toHaveBeenCalled()
    expect(state.generate).toHaveBeenCalledOnce()
  })

  it('com token, gerar outro pede confirmacao porque o atual deixa de valer', async () => {
    state.status = { data: { projectId: 'p', email: 'r@folha', hasToken: true, issuedAt: '2026-09-23T10:00:00Z' }, error: null, isLoading: false }
    renderCard()

    expect(screen.getByText(/Ativo para r@folha/)).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: /Gerar outro/ }))

    expect(state.confirm).toHaveBeenCalledOnce()
    expect(state.generate).toHaveBeenCalledOnce()
  })

  it('revogar so acontece depois de confirmar', async () => {
    state.status = { data: { projectId: 'p', email: 'r@folha', hasToken: true }, error: null, isLoading: false }
    state.confirm.mockResolvedValue(false)
    renderCard()

    await userEvent.setup().click(screen.getByRole('button', { name: /Revogar/ }))

    expect(state.revoke).not.toHaveBeenCalled()
  })
})
