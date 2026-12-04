import { describe, expect, it } from 'vitest'
import { mergeExecutionProgress, type ExecutionProgressRun } from './useExecutionProgress'

const run = (runId: string, sequence: number, overrides: Partial<ExecutionProgressRun> = {}): ExecutionProgressRun => ({
  runId, sequence, executionId: 'e', stepOrder: 1, agentName: 'Developer',
  startedAt: '2026-11-07T00:00:00Z', updatedAt: '2026-11-07T00:00:01Z', endedAt: null,
  status: 'Running', phase: 'Executing', cliStartedAt: null, firstOutputAt: null, lastOutputAt: null,
  toolCalls: 0, currentAction: null, phases: [], ...overrides,
})

describe('cursor de progresso', () => {
  it('deduplica tentativas e rejeita resposta antiga depois de reconectar', () => {
    const completed = run('a', 3, { status: 'Finished', toolCalls: 4 })
    const result = mergeExecutionProgress([completed], [run('a', 1), run('b', 1), run('b', 1)])
    expect(result).toHaveLength(2)
    expect(result[0]).toBe(completed)
    expect(result[0].toolCalls).toBe(4)
  })
  it('preserva tentativas anteriores quando um novo Worker publica outra tentativa', () => {
    const result = mergeExecutionProgress([run('old', 10)], [run('new', 1, { startedAt: '2026-11-07T00:01:00Z' })])
    expect(result.map(item => item.runId)).toEqual(['old', 'new'])
  })
})
