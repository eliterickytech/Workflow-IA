import type { ExecutionDto } from '../../types/api'

/** Usa os resultados estruturados; encerrar chamadas nao comprova o aceite da entrega. */
export function deliveryIssue(execution: ExecutionDto): string | null {
  const verification = [...(execution.actions ?? [])].reverse()
    .find(action => action.actionType === 'checklist.verify')
  if (verification?.status === 'Failed') return verification.error || 'Checklist obrigatório incompleto.'

  const latest = new Map<string, (typeof execution.steps)[number]>()
  for (const step of execution.steps ?? []) latest.set(step.agentName, step)
  for (const step of latest.values()) {
    const fields = step.fields ?? {}
    const values = [...(fields.entrega_status ?? []), ...(fields.parecer ?? []), step.verdict ?? '']
      .map(value => value.trim().toLowerCase())
    if (values.some(value => ['bloqueado', 'blocked', 'ajustar', 'adjust', 'reprovado', 'rejected'].includes(value))) {
      return fields.entrega_pendencia?.join('\n') || `${step.agentName} solicitou ajuste ou bloqueou a entrega.`
    }
  }
  return null
}
