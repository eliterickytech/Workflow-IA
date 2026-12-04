import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { AxiosError, AxiosHeaders } from 'axios'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { Login } from './Login'

const auth = vi.hoisted(() => ({ login: vi.fn(), loginWithGoogle: vi.fn() }))

vi.mock('../lib/auth', () => ({ useAuth: () => auth }))
vi.mock('../components/tour/GuidedTour', () => ({ GuidedTour: () => null }))

function renderLogin(from?: string) {
  return render(
    <MemoryRouter initialEntries={[{ pathname: '/login', state: from ? { from } : null }]}>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="/" element={<p>pagina inicial</p>} />
        <Route path="/execucoes" element={<p>pagina de execucoes</p>} />
      </Routes>
    </MemoryRouter>,
  )
}

function httpError(status: number) {
  return new AxiosError('falha', String(status), undefined, undefined, {
    status,
    statusText: '',
    data: {},
    headers: {},
    config: { headers: new AxiosHeaders() },
  })
}

async function submit(email: string, password: string) {
  const user = userEvent.setup()
  await user.type(screen.getByLabelText('E-mail corporativo'), email)
  await user.type(screen.getByLabelText('Senha'), password)
  await user.click(screen.getByRole('button', { name: /^Entrar$/ }))
}

describe('Login', () => {
  beforeEach(() => {
    auth.login.mockReset()
    auth.loginWithGoogle.mockReset()
  })

  it('entra com as credenciais digitadas e vai para a pagina inicial', async () => {
    auth.login.mockResolvedValue(undefined)
    renderLogin()

    await submit('dev@totvs.com.br', 'segredo')

    expect(auth.login).toHaveBeenCalledWith('dev@totvs.com.br', 'segredo')
    expect(await screen.findByText('pagina inicial')).toBeInTheDocument()
  })

  it('volta para a pagina que exigiu o login', async () => {
    auth.login.mockResolvedValue(undefined)
    renderLogin('/execucoes')

    await submit('dev@totvs.com.br', 'segredo')

    expect(await screen.findByText('pagina de execucoes')).toBeInTheDocument()
  })

  it('mostra credencial invalida quando a API responde 401', async () => {
    auth.login.mockRejectedValue(httpError(401))
    renderLogin()

    await submit('dev@totvs.com.br', 'errada')

    expect(await screen.findByText('E-mail ou senha inválidos.')).toBeInTheDocument()
    expect(screen.queryByText('pagina inicial')).not.toBeInTheDocument()
  })

  it('diferencia API fora do ar de senha errada', async () => {
    auth.login.mockRejectedValue(new Error('Network Error'))
    renderLogin()

    await submit('dev@totvs.com.br', 'segredo')

    expect(await screen.findByText(/Verifique se a API está no ar/)).toBeInTheDocument()
  })
})
