import type { ExecutionPlannedStepDto, ExecutionStepRunDto } from '../../types/api'

/** Retentativas anteriores nao substituem o estado da chamada mais recente. */
export function areStepRunsComplete(runs: ExecutionStepRunDto[]): boolean {
  const latest = new Map<string, ExecutionStepRunDto>()
  for (const run of runs) {
    const key = `${run.stepOrder}:${run.turnIndex ?? ''}`
    const previous = latest.get(key)
    if (!previous || run.startedAt >= previous.startedAt) latest.set(key, run)
  }
  return latest.size > 0 && [...latest.values()].every(run => !!run.endedAt && !run.failed && !run.isSkipped)
}

/** Passagem pelo fluxo e encerramento sem falha sao medidas diferentes. */
export function executionStageProgress(sequence: ReturnType<typeof createStepSequence>, runs: ExecutionStepRunDto[]) {
  const groups = sequence.orders.map(order => runs.filter(run => sequence.owner(run.stepOrder) === order))
  return {
    total: groups.length,
    executed: groups.filter(group => group.some(run => !run.isSkipped)).length,
    completed: groups.filter(areStepRunsComplete).length,
  }
}

export function createStepSequence(planned: ExecutionPlannedStepDto[] = [], runs: { stepOrder: number }[] = []) {
  const configured = [...new Set(planned.map(step => step.order).filter(Number.isFinite))].sort((a, b) => a - b)
  const owner = (order: number) => {
    if (configured.includes(order)) return order
    const candidates = configured.filter(value => Math.floor(value) === Math.floor(order) && value <= order)
    return candidates.at(-1) ?? Math.floor(order)
  }
  const orders = [...new Set([...configured, ...runs.map(run => owner(run.stepOrder))])].sort((a, b) => a - b)
  const position = (order: number) => orders.indexOf(owner(order)) + 1
  const label = (order: number) => configured.length
    ? `${position(order)} de ${orders.length}`
    : String(position(order))
  return { orders, owner, position, label }
}
