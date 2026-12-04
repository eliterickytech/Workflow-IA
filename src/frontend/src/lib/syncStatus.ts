// Sincronizacao do Ambiente (RIC-197): rotulos e mapa visual dos status. `as const`
// em vez de enum por causa do erasableSyntaxOnly do projeto.

export const SYNC_STATUS_LABEL = {
  Pending: 'Pendente',
  Checking: 'Verificando',
  Running: 'Sincronizando',
  Completed: 'Sincronizado',
  Failed: 'falha',
  Skipped: 'Não se aplica',
} as const

export type SyncStatus = keyof typeof SYNC_STATUS_LABEL

export function syncStatusLabel(status: string): string {
  return SYNC_STATUS_LABEL[status as SyncStatus] ?? status.toLowerCase()
}

/** Cor semantica de cada status (variaveis do tema do portal). */
export const SYNC_STATUS_COLOR = {
  Pending: 'var(--fg3)',
  Checking: 'var(--fg3)',
  Running: 'var(--wf-basic, #0c9abe)',
  Completed: 'var(--st-done)',
  Failed: 'var(--st-failed)',
  Skipped: 'var(--fg3)',
} as const

export function syncStatusColor(status: string): string {
  return SYNC_STATUS_COLOR[status as SyncStatus] ?? 'var(--fg3)'
}

/** Icone FontAwesome por status (o Running usa spinner proprio na tela). */
export const SYNC_STATUS_ICON = {
  Pending: 'fa-circle',
  Checking: 'fa-circle-notch fa-spin',
  Running: 'fa-circle-notch fa-spin',
  Completed: 'fa-check',
  Failed: 'fa-xmark',
  Skipped: 'fa-minus',
} as const

export function syncStatusIcon(status: string): string {
  return SYNC_STATUS_ICON[status as SyncStatus] ?? 'fa-circle'
}

/** Concluido para efeito de progresso (anel/contador): concluido ou ignorado. */
export function isSettled(status: string): boolean {
  return status === 'Completed' || status === 'Skipped'
}
