// Campos de exibicao derivados do script (icone e cor), no mesmo espirito do agentDisplay:
// escrita em vermelho, extracao no azul do portal, inativo em cinza.
import type { DbScriptDto } from '../../types/api'

export function scriptVisual(s: Pick<DbScriptDto, 'isActive' | 'writes'>): { icon: string; color: string } {
  if (!s.isActive) return { icon: 'fa-file-circle-question', color: '#6c757d' }
  return s.writes ? { icon: 'fa-pen-to-square', color: '#e2484d' } : { icon: 'fa-file-csv', color: '#0c9abe' }
}

export function fmtDate(iso: string | null | undefined): string {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

export function fmtNumber(n: number): string {
  return n.toLocaleString('pt-BR')
}

/** Placeholders citados no texto dos passos: {"$param":"X"} e {"$optional":"X"}. */
export function placeholdersIn(texts: Array<string | null>): Set<string> {
  const names = new Set<string>()
  const pattern = /"\$(?:param|optional)"\s*:\s*"([A-Za-z_][A-Za-z0-9_]*)"/g
  for (const text of texts) {
    if (!text) continue
    for (const m of text.matchAll(pattern)) names.add(m[1])
  }
  return names
}

/** Os parametros gravados na execucao estao em JSON canonico ("\"GUID\"", "[3,4]"): voltam a texto. */
export function parseCanonical(params: Record<string, string>): Record<string, string> {
  return Object.fromEntries(Object.entries(params).map(([k, v]) => {
    try {
      const parsed: unknown = JSON.parse(v)
      return [k, Array.isArray(parsed) ? parsed.join(', ') : String(parsed)]
    } catch {
      return [k, v]
    }
  }))
}

export const STATUS_LABEL: Record<string, string> = {
  queued: 'Na fila', running: 'Executando', succeeded: 'Concluída', failed: 'Falhou', cancelled: 'Cancelada',
}

export const MODE_LABEL: Record<string, string> = { extract: 'Extração', dryRun: 'Dry-run', apply: 'Apply' }
