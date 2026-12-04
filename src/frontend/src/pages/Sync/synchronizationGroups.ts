import type { CatalogFamilyStatus } from '../../hooks/useCatalogSync'
import type { SyncProcessDto } from '../../types/api'
import { isSettled } from '../../lib/syncStatus'

const names: Record<string, string> = {
  skills: 'Habilidades do projeto', 'harness-skills': 'Habilidades nos assistentes',
  'lessons-learned': 'Lições aprendidas', 'subproject-instructions': 'Instruções dos subprojetos',
  'subproject-diagrams': 'Diagramas dos subprojetos', templates: 'Modelos de documentos',
  'catalog-files': 'Arquivos do catálogo', 'mcp-config': 'Workflow AI no perfil do usuário',
  bootstrap: 'Instruções dos agentes', agents: 'Agentes', instructions: 'Instruções',
}
const auxiliary = new Set(['read-inputs', 'record'])
const familyKey = (name: string) => name.replaceAll('_', '-')
const familyOf = (key: string) => key === 'skills-catalog' ? 'skills' : key === 'skills' ? 'harness-skills' : key

export interface SyncGroup {
  key: string
  description: string
  family?: CatalogFamilyStatus
  process?: SyncProcessDto
  driftCount: number | null
}

export function syncGroups(processes: SyncProcessDto[], families: CatalogFamilyStatus[], statusOf: (p: SyncProcessDto) => string): SyncGroup[] {
  const groups = new Map<string, SyncGroup>()
  for (const family of families) groups.set(familyKey(family.family), {
    key: familyKey(family.family), description: names[familyKey(family.family)] ?? family.family, family, driftCount: family.driftCount,
  })
  for (const process of processes) {
    if (auxiliary.has(process.key)) continue
    const key = familyOf(process.key)
    const group = groups.get(key)
    groups.set(key, {
      ...group, key, description: group?.description ?? names[key] ?? process.displayName, process,
      driftCount: group?.driftCount ?? process.driftCount ?? (isSettled(statusOf(process)) ? 0 : null),
    })
  }
  const ordered = processes.filter(process => !auxiliary.has(process.key)).map(process => familyOf(process.key))
  return [...ordered.map(key => groups.get(key)!), ...[...groups.values()].filter(group => !group.process)]
}
