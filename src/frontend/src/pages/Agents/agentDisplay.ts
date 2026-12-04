// Deriva, no frontend, campos de exibicao que o AgentDto nao traz (sigla, cor).
// As cores das roles centrais espelham o mock do Portal Admin; as demais usam
// uma paleta deterministica do design system. A chave e o NOME interno do
// agente (ProductOwner, ExpertDeveloper…) — antes era a role, hoje == name.

export interface AgentVisual {
  short: string
  color: string
}

const NAME_DISPLAY: Record<string, AgentVisual> = {
  ProductOwner: { short: 'PO', color: '#0c9abe' },
  RequirementsAnalyst: { short: 'RA', color: '#348fe2' },
  SystemsArchitect: { short: 'Arch', color: '#8753de' },
  ExpertDeveloper: { short: 'Dev', color: '#00acac' },
  FrontendSpecialist: { short: 'FE', color: '#f59c1a' },
  CodeReviewer: { short: 'CR', color: '#e2484d' },
  TestingSpecialist: { short: 'TS', color: '#2db88f' },
  TestAutomation: { short: 'TA', color: '#5b62d6' },
  TestingValidator: { short: 'TV', color: '#d35bbf' },
  RoundtableFacilitator: { short: 'Fac', color: '#fb5597' },
  ProductOwnerFinal: { short: 'POF', color: '#0098a6' },
  DevopsEngineer: { short: 'Ops', color: '#6c757d' },
  WorkflowOrchestrator: { short: 'Orq', color: '#7c5cff' },
}

// Paleta de fallback (mesmos tons do tema Color Admin usado no portal).
const FALLBACK_COLORS = ['#348fe2', '#00acac', '#8753de', '#f59c1a', '#e2484d', '#0c9abe', '#fb5597']

function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  if (parts.length === 1) return parts[0].slice(0, 2)
  return (parts[0][0] + parts[1][0]).toUpperCase()
}

function hash(s: string): number {
  let h = 0
  for (let i = 0; i < s.length; i++) h = (h * 31 + s.charCodeAt(i)) | 0
  return Math.abs(h)
}

/** Sigla + cor do agente a partir do nome interno (fallback deterministico). */
export function agentDisplay(name: string): AgentVisual {
  const known = NAME_DISPLAY[name]
  if (known) return known
  return {
    short: initials(name || '?'),
    color: FALLBACK_COLORS[hash(name || '?') % FALLBACK_COLORS.length],
  }
}

/** Tempo relativo em pt-BR ("ha 2 dias", "ha 3 h", "agora"). */
export function relativeTime(iso: string): string {
  const then = new Date(iso).getTime()
  if (Number.isNaN(then)) return '—'
  const diffMs = Date.now() - then
  const min = Math.floor(diffMs / 60_000)
  if (min < 1) return 'agora'
  if (min < 60) return `há ${min} min`
  const h = Math.floor(min / 60)
  if (h < 24) return `há ${h} h`
  const d = Math.floor(h / 24)
  if (d < 7) return `há ${d} ${d === 1 ? 'dia' : 'dias'}`
  const w = Math.floor(d / 7)
  if (w < 5) return `há ${w} ${w === 1 ? 'semana' : 'semanas'}`
  const mo = Math.floor(d / 30)
  return `há ${mo} ${mo === 1 ? 'mês' : 'meses'}`
}
