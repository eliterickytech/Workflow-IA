import { beforeEach, describe, expect, it, vi } from 'vitest'
import { startActivityExecution } from './executionLaunch'

const requests = vi.hoisted(() => ({ post: vi.fn(), get: vi.fn() }))
vi.mock('./api', () => ({ api: requests }))
const request = { llmProviderId: 'kiro', executionRouteMode: 'cli' as const, executionChannel: 'Local', requestId: 'same-request' }

describe('inicio idempotente da atividade', () => {
  beforeEach(() => { vi.clearAllMocks() })
  it('consulta o ID solicitado quando a resposta se perde sem repetir o inicio', async () => {
    requests.post.mockRejectedValue(new Error('timeout'))
    requests.get.mockResolvedValueOnce({ data: { id: 'same-request', status: 'Running' } })
      .mockResolvedValueOnce({ data: { lastExecutionId: 'same-request' } })
    const result = await startActivityExecution('activity', request)
    expect(result.id).toBe('same-request')
    expect(requests.get).toHaveBeenCalledWith('/api/executions/same-request')
    expect(requests.post).toHaveBeenCalledTimes(1)
    expect(requests.post.mock.invocationCallOrder[0]).toBeLessThan(requests.get.mock.invocationCallOrder[0])
  })
  it('estado ainda desconhecido permanece como erro, sem criar outra execucao', async () => {
    const timeout = new Error('timeout')
    requests.post.mockRejectedValue(timeout)
    requests.get.mockRejectedValue(new Error('not found'))
    await expect(startActivityExecution('activity', request)).rejects.toBe(timeout)
    expect(requests.post).toHaveBeenCalledTimes(1)
  })
  it('nao navega para um historico antigo quando o job ainda nao apareceu na atividade', async () => {
    const timeout = new Error('timeout')
    requests.post.mockRejectedValue(timeout)
    requests.get.mockResolvedValueOnce({ data: { id: 'same-request' } })
      .mockResolvedValueOnce({ data: { lastExecutionId: 'old-execution' } })
    await expect(startActivityExecution('activity', request)).rejects.toBe(timeout)
    expect(requests.post).toHaveBeenCalledTimes(1)
  })
  it('recusa HTTP nao e convertida em consulta de reconciliacao', async () => {
    const rejected = { response: { status: 400 } }
    requests.post.mockRejectedValue(rejected)
    await expect(startActivityExecution('activity', request)).rejects.toBe(rejected)
    expect(requests.get).not.toHaveBeenCalled()
  })
})
