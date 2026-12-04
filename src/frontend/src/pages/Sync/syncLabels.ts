// syncLabels.ts - rotulos e traducoes compartilhados pela tela /sync (Ambiente + Catalogo).
// Fora dos componentes porque o Fast Refresh do Vite so troca a quente modulo que exporta
// apenas componentes.
import axios from 'axios'
import type { CatalogSyncRunResult } from '../../hooks/useCatalogSync'

export const CATALOG_ACTION_LABEL: Record<string, string> = {
  import: 'importado do arquivo',
  export: 'projetado no arquivo',
  conflict: 'conflito',
  skipped: 'ignorado',
  none: 'sem mudança',
}

/** Colunas do resumo do run, na ordem da tabela. */
export const CATALOG_ACTION_COLUMNS = [
  { action: 'import', label: 'Importados' },
  { action: 'export', label: 'Projetados' },
  { action: 'conflict', label: 'Conflitos' },
  { action: 'skipped', label: 'Ignorados' },
  { action: 'none', label: 'Sem mudança' },
] as const

export interface CatalogFamilySummary {
  family: string
  total: number
  counts: Record<string, number>
}

/** Contagem por familia e acao do run, para a tabela de resultado (maior familia primeiro). */
export function summarizeCatalogResult(result: CatalogSyncRunResult): CatalogFamilySummary[] {
  const byFamily = new Map<string, Record<string, number>>()
  for (const item of result.items) {
    const counts = byFamily.get(item.family) ?? {}
    counts[item.action] = (counts[item.action] ?? 0) + 1
    byFamily.set(item.family, counts)
  }
  return [...byFamily.entries()]
    .map(([family, counts]) => ({ family, counts, total: Object.values(counts).reduce((a, b) => a + b, 0) }))
    .sort((a, b) => b.total - a.total)
}

/** Modo devolvido pelo run do sincronizador de catalogos (ECatalogSyncMode). */
export const CATALOG_MODE_LABEL: Record<number, string> = { 0: 'simulação', 1: 'sincronização', 2: 'remoção de órfãos', 3: 'carga inicial' }

/** De que lado esta a verdade de cada familia. Espelha `catalog_families.direction` — sem isso a
 *  tabela mostra "60 divergentes" sem dizer para que lado a correcao vai. */
export const FAMILY_DIRECTION: Record<string, string> = {
  'lessons-learned': 'arquivo ↔ banco',
  'activity-outputs': 'arquivo → banco',
  skills: 'banco → arquivo',
  agents: 'banco → arquivo',
  instructions: 'banco → arquivo',
  guardrails: 'banco → arquivo',
  templates: 'banco → arquivo',
  'subproject-instructions': 'banco → arquivo',
  'subproject-diagrams': 'banco → arquivo',
  bootstrap: 'banco → arquivo',
  'mcp-config': 'banco → arquivo',
  'catalog-files': 'banco → arquivo',
}

/**
 * Traduz a falha do run do catalogo para algo acionavel. "Falha ao sincronizar" sem o motivo
 * transformou o diagnostico em adivinhacao: um 403 (perfil sem permissao) e um 409 (sync ja em
 * andamento) sao problemas completamente diferentes e apareciam com o mesmo texto.
 */
export function describeCatalogError(err: unknown): string {
  if (!axios.isAxiosError(err))
    return 'Falha inesperada ao sincronizar.'

  if (!err.response)
    return 'A API não respondeu. Verifique se ela está no ar.'

  const detail = err.response.data?.message ?? err.response.data?.detail ?? ''

  switch (err.response.status) {
    case 401:
      return 'Sessão expirada (401). Entre novamente.'
    case 403:
      return 'Sem permissão para esta operação (403). Remover órfãos exige perfil Administrador; se a sincronização comum também for negada, a API em execução está desatualizada.'
    case 409:
      return `Já existe uma sincronização em andamento neste escopo (409). ${detail}`.trim()
    default:
      return `A API respondeu ${err.response.status}. ${detail}`.trim()
  }
}

export const fmtDateTime = (iso?: string | null) => (iso ? new Date(iso).toLocaleString('pt-BR', {
  day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
}) : null)
