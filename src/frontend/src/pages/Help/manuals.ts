export type ManualId = 'usuario' | 'tecnica'

export interface ManualInfo {
  id: ManualId
  label: string
  icon: string
  source: string
  url: string
}

export const MANUALS: Record<ManualId, ManualInfo> = {
  usuario: {
    id: 'usuario', label: 'Manual do usuário', icon: 'fa-book-open',
    source: 'docs/manual/index.html', url: '/manuals/manual/index.html',
  },
  tecnica: {
    id: 'tecnica', label: 'Documentação técnica', icon: 'fa-code',
    source: 'docs/documentacao-tecnica/index.html', url: '/manuals/documentacao-tecnica/index.html',
  },
}

export const MANUAL_ORDER: ManualId[] = ['usuario', 'tecnica']
export function isManualId(value: string | undefined): value is ManualId {
  return value === 'usuario' || value === 'tecnica'
}
