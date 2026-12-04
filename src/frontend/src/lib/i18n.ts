/**
 * Traduções de termos visíveis ao usuário.
 *
 * Mantenha os IDENTIFICADORES (valores de enum vindos da API/Mongo) em
 * inglês — eles são contrato. Só traduza no momento de exibir.
 *
 * Padrão de uso:
 *   <StatusBadge status={execution.status} />   // helper interno traduz
 *   {statusLabel(execution.status)}             // chamada direta
 *
 * NUNCA: <span>{execution.status}</span>
 */

/** Status de execução de workflow / atividade. */
export function statusLabel(status: string | null | undefined): string {
  if (!status) return '—'
  const m: Record<string, string> = {
    Running: 'Em execução',
    Completed: 'Finalizado',
    Failed: 'Falhou',
    Cancelled: 'Cancelado',
    Pending: 'Pendente',
    Queued: 'Na fila',
    AwaitingApproval: 'Aguardando aprovação',
    AwaitingClosure: 'Aguardando fechamento',
    Rejected: 'Rejeitado',
  }
  return m[status] ?? status
}

/** Status de gate de aprovação. */
export function gateStatusLabel(status: string | null | undefined): string {
  if (!status) return '—'
  const m: Record<string, string> = {
    Pending: 'Pendente',
    Decided: 'Decidido',
    Cancelled: 'Cancelado',
    TimedOut: 'Tempo esgotado',
  }
  return m[status] ?? status
}

/**
 * Nome do gate de aprovação vindo da API. O backend nomeia o gate como
 * `step-{ordem}` (MafStepExecutor) e esse valor é CONTRATO — chave de busca do
 * gate ativo e dado persistido. Aqui ele só vira rótulo em português.
 */
export function gateNameLabel(name: string | null | undefined, stepLabel?: (order: number) => string): string {
  if (!name) return '—'
  const m = /^step-(.+)$/i.exec(name.trim())
  return m ? `Etapa ${stepLabel && Number.isFinite(Number(m[1])) ? stepLabel(Number(m[1])) : m[1]}` : name
}

export function gateDetailsLabel(details: string, stepLabel?: (order: number) => string): string {
  return stepLabel
    ? details.replace(/^(?:Step|Etapa)\s+(\d+(?:\.\d+)?)\b/i, (_, order: string) => `Etapa ${stepLabel(Number(order))}`)
    : details
}

/** Veredito do gate / verdict final da execução. */
export function verdictLabel(verdict: string | null | undefined): string {
  if (!verdict) return '—'
  const m: Record<string, string> = {
    approved: 'Aprovado',
    rejected: 'Rejeitado',
    adjust: 'Ajustar',
    accepted: 'Aceito',
    skipped: 'Pulado',
    delivered: 'Entregue',
    blocked: 'Bloqueado',
    none: '—',
  }
  return m[verdict.toLowerCase()] ?? verdict
}

/** Estado simples (ativo/inativo). */
export function activeLabel(isActive: boolean | null | undefined): string {
  return isActive ? 'Ativa' : 'Inativa'
}

/** Modo de execução do step. */
export function executionModeLabel(mode: string | null | undefined): string {
  if (!mode) return '—'
  const m: Record<string, string> = {
    Cli: 'CLI',
    Maf: 'MAF',
    Chat: 'Chat',
  }
  return m[mode] ?? mode
}

/** Tipo de ação registrada na timeline. */
export function actionTypeLabel(t: string | null | undefined): string {
  if (!t) return '—'
  const m: Record<string, string> = {
    Hook: 'Hook',
    Bash: 'Bash',
    Command: 'Comando',
    Edit: 'Edição',
    Write: 'Escrita',
    Read: 'Leitura',
    Grep: 'Busca',
  }
  return m[t] ?? t
}
