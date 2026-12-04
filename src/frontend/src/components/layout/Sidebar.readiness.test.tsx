import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { Sidebar } from './Sidebar'

const state = vi.hoisted(() => ({ needsConfiguration: false, locked: false }))
vi.mock('../../lib/auth', () => ({ useAuth: () => ({ user: {
  displayName: 'Administrador', needsConfiguration: state.needsConfiguration, allowedAreas: null,
} }) }))
vi.mock('../../hooks/useActivities', () => ({ useMyProjects: () => ({ data: [] }) }))
vi.mock('../preflight/readiness', () => ({ useReadiness: () => ({ locked: state.locked }) }))

describe('acesso a recuperacao do ambiente', () => {
  it.each([[true, false], [false, true]])('mantem sincronizacao acessivel com configuracao=%s e bloqueio IA=%s', (needsConfiguration, locked) => {
    Object.assign(state, { needsConfiguration, locked })
    render(<MemoryRouter><Sidebar minified={false} onToggleMin={vi.fn()} /></MemoryRouter>)
    expect(screen.getByRole('link', { name: 'Sincronização' })).toHaveAttribute('href', '/sync')
    expect(screen.getByRole('link', { name: 'Configuração pessoal' })).toHaveAttribute('href', '/settings/personal')
    expect(screen.getByLabelText('Atividades')).toHaveAttribute('aria-disabled', 'true')
  })
})
