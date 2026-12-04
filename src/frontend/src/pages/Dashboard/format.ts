// Helpers de formatacao e cores do Dashboard.

export const fmtUSD = (v: number) =>
  '$' + v.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

// Custo com mais precisao para valores pequenos (ex.: custo medio por agente),
// evitando que centavos de fracao apareçam como "$0.00".
export const fmtUSDp = (v: number) =>
  '$' + v.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: v < 0.1 ? 4 : 2 })

export const fmtMin = (s: number) => Math.floor(s / 60) + 'm' + (s % 60).toString().padStart(2, '0') + 's'

// Tempo no formato "00h 00m" (horas e minutos, ambos com 2 digitos).
export const fmtHm = (s: number) => {
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  return `${h.toString().padStart(2, '0')}h ${m.toString().padStart(2, '0')}m`
}

export function fmtTokens(v: number): string {
  if (v >= 1_000_000) return (v / 1_000_000).toFixed(1) + 'M'
  if (v >= 1_000) return (v / 1_000).toFixed(1) + 'k'
  return String(v)
}

const WF_COLORS: Record<string, string> = {
  basic: 'var(--wf-basic)',
  middle: 'var(--wf-middle)',
  'sdd-simple': 'var(--wf-sdd)',
}

const PALETTE = ['#0c9abe', '#348fe2', '#8753de', '#00acac', '#f59c1a', '#fb5597', '#90ca4b', '#727cb6']

export function colorForWorkflow(label: string, index = 0): string {
  return WF_COLORS[label] ?? PALETTE[index % PALETTE.length]
}

export function colorForIndex(index: number): string {
  return PALETTE[index % PALETTE.length]
}

export function minutesAgo(iso: string): number {
  const ms = Date.now() - new Date(iso).getTime()
  return Math.max(0, Math.floor(ms / 60000))
}

// Duracao legivel a partir de milissegundos, na maior unidade que faz sentido:
// "850 ms", "4,2 s", "3min 05s", "1h 05min", "2d 03h".
export function fmtDuration(ms: number): string {
  const v = Math.max(0, Math.round(ms))
  if (v < 1000) return `${v} ms`
  const totalSec = Math.floor(v / 1000)
  if (totalSec < 60) return `${(v / 1000).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} s`
  const totalMin = Math.floor(totalSec / 60)
  if (totalMin < 60) return `${totalMin}min ${(totalSec % 60).toString().padStart(2, '0')}s`
  const totalH = Math.floor(totalMin / 60)
  if (totalH < 24) return `${totalH}h ${(totalMin % 60).toString().padStart(2, '0')}min`
  return `${Math.floor(totalH / 24)}d ${(totalH % 24).toString().padStart(2, '0')}h`
}

// Milissegundos em minutos com ate 2 casas ("0,02 min", "12,5 min"): o drawer da tabela
// ao vivo informa o tempo dos hooks em minutos.
export function fmtMinutes(ms: number): string {
  const min = Math.max(0, ms) / 60000
  return `${min.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} min`
}

// Rotulo da ISSUE de uma execucao: "CHAVE · Titulo"; sem titulo, so a chave; sem nada
// cadastrado, o inicio do id da execucao (ultimo recurso).
export function issueLabel(e: {
  id: string
  issue?: string | null
  issueTitle?: string | null
  activityName?: string | null
}): string {
  if (e.issue && e.issueTitle) return `${e.issue} · ${e.issueTitle}`
  if (e.activityName?.trim()) {
    const [key, ...rest] = e.activityName.split(' - ')
    const title = rest.join(' - ').trim()
    return title ? `${key.trim()} · ${title}` : key.trim()
  }
  return e.issue || e.id.slice(0, 8)
}

// Data e hora curtas em pt-BR ("11/10/2026 14:05").
export function fmtDateTime(iso: string): string {
  const d = new Date(iso)
  return d.toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })
}
