import { act, render, screen, within, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { CatalogSyncStatus } from '../../hooks/useCatalogSync'
import type { SyncStateDto } from '../../types/api'
import { SyncEnvironmentPage } from './SyncEnvironmentPage'
import { CatalogSyncRedirect } from './CatalogSyncRedirect'
import { runEnvironmentSync } from '../../hooks/useEnvironmentSync'

const state = vi.hoisted(() => ({
  isAdmin: false,
  isGlobalAdmin: false,
  environmentProject: undefined as string | undefined,
  catalogProject: undefined as string | undefined,
  catalogEnabled: false,
  sync: undefined as SyncStateDto | undefined,
  checking: false,
  catalog: undefined as CatalogSyncStatus | undefined,
  runCatalog: vi.fn(),
  prune: vi.fn(),
  refreshUser: vi.fn(),
}))

vi.mock('../../lib/auth', () => ({
  useAuth: () => ({ isAdmin: state.isAdmin, isGlobalAdmin: state.isGlobalAdmin, user: { projectId: 'p-1' }, refreshUser: state.refreshUser }),
}))
vi.mock('../../hooks/useProjects', () => ({
  useProjects: (enabled: boolean) => ({ data: enabled ? [{ id: 'p-1', name: 'Projeto A', isActive: true }, { id: 'p-2', name: 'Projeto B', isActive: true }] : undefined }),
}))
vi.mock('../../components/feedback/Feedback', () => ({
  useConfirm: () => vi.fn().mockResolvedValue(true),
}))
vi.mock('../../hooks/useEnvironmentSync', () => ({
  useSyncState: (_enabled: boolean, projectId?: string) => { state.environmentProject = projectId; return { data: state.sync, isLoading: false, isFetching: state.checking, isError: false, refetch: vi.fn() } },
  environmentSyncKey: ['environment-sync'],
  runEnvironmentSync: vi.fn(),
}))
vi.mock('../../hooks/useCatalogSync', async (orig) => ({
  ...(await orig<typeof import('../../hooks/useCatalogSync')>()),
  useCatalogSyncStatus: (projectId?: string, enabled = true) => { state.catalogProject = projectId; state.catalogEnabled = enabled; return { data: state.catalog, isLoading: false } },
  useRunCatalogSync: () => ({ mutateAsync: state.runCatalog, isPending: false }),
  usePruneCatalogSync: () => ({ mutateAsync: state.prune, isPending: false }),
}))

function Where() {
  const l = useLocation()
  return <output data-testid="where">{l.pathname + l.search}</output>
}

function renderAt(url: string) {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path="/sync" element={<><SyncEnvironmentPage /><Where /></>} />
          <Route path="/settings/catalog-sync" element={<CatalogSyncRedirect />} />
          <Route path="*" element={<Where />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('Sincronizacao unificada por grupos', () => {
  beforeEach(() => {
    vi.mocked(runEnvironmentSync).mockReset()
    state.refreshUser.mockReset().mockResolvedValue(undefined)
    state.isAdmin = false
    state.isGlobalAdmin = false
    state.checking = false
    state.runCatalog.mockReset().mockResolvedValue({ runId: 'r', mode: 1, repoAvailable: true, items: [], counts: {} })
    state.prune.mockReset().mockResolvedValue({ runId: 'p', mode: 2, repoAvailable: true, items: [], counts: {} })
    state.sync = {
      projectId: 'p-1',
      updatedAt: '2026-10-10T12:30:00Z',
      allCompleted: false,
      processes: [
        { key: 'bootstrap', displayName: 'AGENTS.md', toolTip: '', status: 'Completed', targetPaths: ['AGENTS.md'], updatedAt: '2026-10-10T12:30:00Z' },
        { key: 'skills', displayName: 'Skills', toolTip: '', status: 'Failed', error: 'disco cheio', targetPaths: ['a', 'b'], updatedAt: '2026-10-10T12:29:00Z' },
      ],
    }
    state.catalog = {
      repoAvailable: true,
      lastScannedAt: '2026-10-10T12:00:00Z',
      families: [
        { family: 'skills', aggregateHash: 'h1', totalCount: 10, driftCount: 2 },
        { family: 'lessons-learned', aggregateHash: 'h2', totalCount: 5, driftCount: 0 },
      ],
    }
  })

  it('abre todos os grupos fechados, com descricao e contagem real, sem abas', () => {
    state.sync!.processes[1].status = 'Pending'
    const { container } = renderAt('/sync')
    const groups = container.querySelectorAll('.sync-groups > details')
    expect(groups).toHaveLength(4)
    groups.forEach(group => expect(group).not.toHaveAttribute('open'))
    const skills = screen.getByText('Habilidades do projeto').closest('summary')!
    expect(within(skills).getByText('2 registros dessincronizados')).toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'Seção da sincronização' })).not.toBeInTheDocument()
    expect(screen.getByText('50%')).toBeInTheDocument()
    expect(runEnvironmentSync).not.toHaveBeenCalled()
    expect(state.runCatalog).not.toHaveBeenCalled()
  })

  it('reaproveita o catalogo da consulta unificada sem disparar a segunda consulta', () => {
    state.sync!.catalog = state.catalog
    renderAt('/sync')
    expect(state.catalogEnabled).toBe(false)
    expect(screen.getByText('Habilidades do projeto').closest('summary')).toHaveTextContent('2 registros dessincronizados')
  })

  it('preserva grupos do ambiente quando o catalogo falha sem disparar consulta duplicada', () => {
    state.sync!.catalogError = 'Falha no catalogo'
    renderAt('/sync')
    expect(state.catalogEnabled).toBe(false)
    expect(screen.getByText('Instruções dos agentes')).toBeInTheDocument()
    expect(screen.getByText('Não foi possível verificar o catálogo.')).toBeVisible()
  })

  it('expande apenas o grupo escolhido e mostra seus detalhes', async () => {
    renderAt('/sync?tab=catalogo')
    const title = screen.getByText('Habilidades do projeto')
    await userEvent.setup().click(title)
    expect(title.closest('details')).toHaveAttribute('open')
    expect(screen.getByText('Lições aprendidas').closest('details')).not.toHaveAttribute('open')
    expect(screen.getByText(/Situação do catálogo: Pendente/)).toBeVisible()
  })

  it.each([false, true])('oculta filtro de projeto de usuarios e admins de projeto (%s)', isAdmin => {
    state.isAdmin = isAdmin
    renderAt('/sync?projectId=p-2')
    expect(screen.queryByRole('combobox', { name: 'Projeto da sincronizacao' })).not.toBeInTheDocument()
    expect(state.environmentProject).toBeUndefined()
    expect(state.catalogProject).toBeUndefined()
  })

  it('global escolhe projeto para as duas fontes e os grupos voltam fechados', async () => {
    state.isGlobalAdmin = true
    renderAt('/sync?returnTo=%2Factivities')
    await userEvent.setup().click(screen.getByText('Lições aprendidas'))
    await userEvent.setup().selectOptions(screen.getByRole('combobox', { name: 'Projeto da sincronizacao' }), 'p-2')
    expect(state.environmentProject).toBe('p-2')
    expect(state.catalogProject).toBe('p-2')
    expect(screen.getByTestId('where')).toHaveTextContent('returnTo=%2Factivities')
    expect(screen.getByText('Lições aprendidas').closest('details')).not.toHaveAttribute('open')
    expect(state.runCatalog).not.toHaveBeenCalled()
  })

  it('nao usa a data da verificacao como ultima sincronizacao', () => {
    state.sync!.updatedAt = null
    renderAt('/sync?tab=catalogo')
    const last = screen.getByText('Última sincronização').closest('.stat-card')!
    expect(within(last as HTMLElement).getByText('nunca sincronizado')).toBeInTheDocument()
  })

  it('sincroniza os grupos em uma unica operacao do ambiente', async () => {
    renderAt('/sync')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Sincronizar' }))
    await waitFor(() => expect(state.refreshUser).toHaveBeenCalledTimes(1))
    expect(state.runCatalog).not.toHaveBeenCalled()
    expect(runEnvironmentSync).toHaveBeenCalledTimes(1)
    expect(state.refreshUser).toHaveBeenCalledTimes(1)
  })

  it('mantem o percentual do run durante uma atualizacao do estado', async () => {
    let finish: (() => void) | undefined
    vi.mocked(runEnvironmentSync).mockImplementation(onStep => new Promise(resolve => {
      finish = () => resolve(state.sync!)
      onStep({ processKey: 'bootstrap', status: 'Completed', itemIndex: 1, itemTotal: 1 })
      onStep({ processKey: 'skills', status: 'Running', itemIndex: 1, itemTotal: 2 })
    }))
    const view = renderAt('/sync')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Sincronizar' }))
    expect(await screen.findByText('75%')).toBeInTheDocument()
    state.checking = true
    await act(async () => { await Promise.resolve() })
    expect(view.container.querySelector('.kpi-hero')).toHaveTextContent('75%')
    expect(screen.queryByText(/verificando/i)).not.toBeInTheDocument()
    await act(async () => finish?.())
  })

  it('mostra os contadores nos grupos fechados na ordem da execucao e preserva os concluidos', async () => {
    const bootstrap = state.sync!.processes[0]
    const skills = { ...state.sync!.processes[1], key: 'skills-catalog' }
    state.sync!.processes = [skills, bootstrap]
    let report: Parameters<typeof runEnvironmentSync>[0] | undefined
    let finish: (() => void) | undefined
    vi.mocked(runEnvironmentSync).mockImplementation(onStep => new Promise(resolve => {
      report = onStep
      finish = () => resolve(state.sync!)
    }))
    const view = renderAt('/sync')
    const summaries = [...view.container.querySelectorAll('.sync-groups summary')]
    expect(summaries[0]).toHaveTextContent('Habilidades do projeto')
    expect(summaries[1]).toHaveTextContent('Instruções dos agentes')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Sincronizar' }))
    await waitFor(() => expect(report).toBeDefined())

    act(() => report?.({ processKey: skills.key, status: 'Running', itemIndex: 1, itemTotal: 50 }))
    expect(summaries[0]).toHaveTextContent('1/50')
    act(() => report?.({ processKey: skills.key, status: 'Running', itemIndex: 2, itemTotal: 50 }))
    expect(summaries[0]).toHaveTextContent('2/50')
    act(() => {
      report?.({ processKey: skills.key, status: 'Completed', itemIndex: 0, itemTotal: 0 })
      report?.({ processKey: bootstrap.key, status: 'Running', itemIndex: 1, itemTotal: 2 })
    })
    expect(summaries[0]).toHaveTextContent('50/50')
    expect(summaries[1]).toHaveTextContent('1/2')
    expect(summaries[0].closest('details')).not.toHaveAttribute('open')
    expect(view.container.querySelector('.sync-groups')?.parentElement?.querySelector(':scope > [role="status"]')).toBeNull()
    await act(async () => finish?.())
    expect(summaries[0]).toHaveTextContent('50/50')
  })

  it('mantem erro de ambiente visivel e permite nova tentativa', async () => {
    vi.mocked(runEnvironmentSync).mockRejectedValueOnce(new Error('Conexao perdida'))
    renderAt('/sync')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Sincronizar' }))
    expect(await screen.findByText(/Conexao perdida/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Tentar novamente' })).toBeEnabled()
  })

  it('nao libera continuar com catalogo pendente mesmo com ambiente em dia', () => {
    state.sync!.processes.forEach(p => { p.status = 'Completed' })
    renderAt('/sync?returnTo=%2Factivities')
    expect(screen.getByRole('button', { name: /Continuar/ })).toBeDisabled()
  })

  it('somente administrador pode remover orfaos, com confirmacao preservada', async () => {
    state.isAdmin = true
    renderAt('/sync')
    await userEvent.setup().click(screen.getByRole('button', { name: /Remover órfãos/ }))
    expect(state.prune).toHaveBeenCalledTimes(1)
    expect(state.runCatalog).not.toHaveBeenCalled()
    expect(runEnvironmentSync).not.toHaveBeenCalled()
  })

  it('redireciona links antigos para sync preservando retorno e projeto', () => {
    renderAt('/settings/catalog-sync?returnTo=%2Fx&projectId=p-2&tab=catalogo')
    expect(screen.getByTestId('where')).toHaveTextContent('/sync?returnTo=%2Fx&projectId=p-2')
  })
})
