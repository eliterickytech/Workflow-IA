import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AuditLogsPage } from './AuditLogsPage'

vi.mock('../../hooks/useAuditLogs', () => ({ useAuditLogs: () => ({ data: { items: [{
  id: 'log-1', action: 'http post /api/executions/{id}/hook-events', actorUserId: 'user-1', actorEmail: 'dev@example.test',
  timestamp: '2026-10-12T12:00:00Z', details: {}, channel: 'http', category: 'workflow', result: 'success',
  actorRoles: ['Desenvolvedor'], targetLabel: 'Execução de sincronização', targetId: 'run-1', targetType: 'execution',
  originExecutionId: 'run-1', originIssueKey: 'RIC-282', originIssueTitle: 'Sincronização',
  method: 'POST', path: '/api/executions/run-1/hook-events', statusCode: 200, durationMs: 15,
  request: '{"hookName":"secret_scan"}', response: '{"accepted":true}',
}], total: 1 } }) }))

describe('AuditLogsPage', () => {
  it('mostra perfil, alvo, caminho real, origem e os payloads tipados mesmo sem details', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter><AuditLogsPage /></MemoryRouter>)
    expect(screen.getByText('Desenvolvedor')).toBeInTheDocument()
    expect(screen.getByText('Execução de sincronização')).toBeInTheDocument()
    expect(screen.getByText('POST /api/executions/run-1/hook-events')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'RIC-282' })).toHaveAttribute('href', '/executions/run-1')
    await user.click(screen.getByRole('button', { name: /Ver detalhes de/ }))
    expect(screen.getByText('"secret_scan"')).toBeInTheDocument()
    expect(screen.getByText('accepted')).toBeInTheDocument()
    expect(screen.getByText('HTTP 200 · 15 ms')).toBeInTheDocument()
  })
})
