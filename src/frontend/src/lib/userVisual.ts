// Helpers visuais compartilhados pelas telas que listam usuarios:
// avatar colorido por hash do email, iniciais e formatacao de "ultimo login"
// em tempo relativo curto.

export interface UserVisualInput {
  email: string
  displayName?: string | null
}

/** Iniciais (max 2 chars) — usa displayName, fallback pro local-part do email. */
export function initials(u: UserVisualInput): string {
  const base = (u.displayName || u.email.split('@')[0] || '?').trim()
  const parts = base.split(/\s+/).filter(Boolean)
  if (parts.length >= 2) return (parts[0][0] + parts[1][0]).toUpperCase()
  return base.slice(0, 2).toUpperCase()
}

const AV_COLORS = [
  '#2dd4bf', '#60a5fa', '#a78bfa', '#f472b6', '#fb923c',
  '#facc15', '#34d399', '#38bdf8', '#fb7185', '#c084fc',
]

/** Cor estavel por hash do email (mesma cor sempre pro mesmo usuario). */
export function avatarColor(email: string): string {
  let h = 0
  for (let i = 0; i < email.length; i++) h = (h * 31 + email.charCodeAt(i)) >>> 0
  return AV_COLORS[h % AV_COLORS.length]
}

/** Tempo relativo curto em pt-BR: "agora", "ha 18 min", "ha 2 h", "ontem", "ha 4 dias", "ha 3 semanas". */
export function relTime(iso: string | null | undefined): string {
  if (!iso) return 'nunca'
  const ms = Date.now() - new Date(iso).getTime()
  const min = Math.floor(ms / 60_000)
  if (min < 2) return 'agora'
  if (min < 60) return `há ${min} min`
  const h = Math.floor(min / 60)
  if (h < 24) return `há ${h} h`
  const d = Math.floor(h / 24)
  if (d === 1) return 'ontem'
  if (d < 7) return `há ${d} dias`
  const w = Math.floor(d / 7)
  if (w < 5) return `há ${w} semana${w !== 1 ? 's' : ''}`
  const mo = Math.floor(d / 30)
  return `há ${mo} mes${mo !== 1 ? 'es' : ''}`
}
