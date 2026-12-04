import { beforeEach, describe, expect, it, vi } from 'vitest'
import { runEnvironmentSync } from './useEnvironmentSync'

const connection = vi.hoisted(() => ({ on: vi.fn(), start: vi.fn(), invoke: vi.fn(), off: vi.fn(), stop: vi.fn() }))
vi.mock('../lib/signalr', () => ({ createEnvironmentSyncConnection: () => connection }))

describe('escopo da sincronizacao ao vivo', () => {
  beforeEach(() => { vi.clearAllMocks(); connection.start.mockResolvedValue(undefined); connection.stop.mockResolvedValue(undefined); connection.invoke.mockResolvedValue({}) })
  it('preserva o contrato Run anterior quando usa o projeto ativo', async () => {
    await runEnvironmentSync(vi.fn(), 'skills')
    expect(connection.invoke).toHaveBeenCalledWith('Run', 'skills')
    expect(connection.stop).toHaveBeenCalledTimes(1)
  })
  it('envia o projeto explicitamente no contrato do filtro global', async () => {
    await runEnvironmentSync(vi.fn(), undefined, 'project-2')
    expect(connection.invoke).toHaveBeenCalledWith('RunProject', null, 'project-2')
    expect(connection.stop).toHaveBeenCalledTimes(1)
  })
  it('encerra a conexao e remove o listener quando a abertura falha', async () => {
    connection.start.mockRejectedValueOnce(new Error('Falha de conexao'))
    await expect(runEnvironmentSync(vi.fn())).rejects.toThrow('Falha de conexao')
    expect(connection.off).toHaveBeenCalledWith('SyncProgress')
    expect(connection.stop).toHaveBeenCalledTimes(1)
    expect(connection.invoke).not.toHaveBeenCalled()
  })
})
