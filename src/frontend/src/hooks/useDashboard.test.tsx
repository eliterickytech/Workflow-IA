import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { periodExecutionsKey, usePeriodExecutions } from './useDashboard'

const get = vi.hoisted(() => vi.fn())

vi.mock('../lib/api', () => ({ api: { get } }))

function wrapper(client: QueryClient) {
  return ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>
}

describe('usePeriodExecutions', () => {
  beforeEach(() => {
    get.mockReset()
    get.mockResolvedValue({ data: { items: [], total: 0, page: 2, pageSize: 10, totalPages: 0 } })
  })

  it('busca a grade do Painel no endpoint proprio do projeto ativo, nao no /api/executions', async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const { result } = renderHook(
      () => usePeriodExecutions({ from: '2026-10-01T00:00:00Z', to: '2026-10-27T00:00:00Z' }, 2, 10),
      { wrapper: wrapper(client) },
    )

    await waitFor(() => expect(result.current.isSuccess).toBe(true))

    expect(get).toHaveBeenCalledWith('/api/dashboard/executions', {
      params: { from: '2026-10-01T00:00:00Z', to: '2026-10-27T00:00:00Z', page: 2, pageSize: 10 },
    })
    expect(client.getQueryCache().findAll({ queryKey: periodExecutionsKey })).toHaveLength(1)
  })
})
