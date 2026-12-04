import { PoButton } from '../../components/po/Controls'
import type { SyncGroup } from './synchronizationGroups'
import type { SyncProcessDto } from '../../types/api'
import type { LiveProgress } from './EnvironmentSyncSection'
import { FAMILY_DIRECTION } from './syncLabels'
import { syncStatusLabel } from '../../lib/syncStatus'

interface Props {
  groups: SyncGroup[]
  checking: boolean
  busy: boolean
  live: Record<string, LiveProgress>
  statusOf: (p: SyncProcessDto) => string
  onRun: (key: string) => void
}

export function SyncGroups({ groups, checking, busy, live, statusOf, onRun }: Props) {
  return <div className="sync-groups" style={{ display: 'grid', gap: 10 }}>
    {groups.map(group => {
      const process = group.process
      const progress = process ? live[process.key] : undefined
      const status = process ? statusOf(process) : undefined
      const error = status === 'Running' ? progress?.error : progress?.error ?? process?.error
      const counter = progress ? `${progress.itemIndex}/${progress.itemTotal || (progress.status === 'Running' ? '–' : '0')}` : null
      return <details key={group.key} className="panel" style={{ margin: 0 }}>
        <summary style={{ padding: '18px 20px', cursor: 'pointer', overflowWrap: 'anywhere' }}>
          <span style={{ display: 'inline-flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 12, width: 'calc(100% - 24px)', verticalAlign: 'middle' }}>
            <strong>{group.description}</strong>
            <span className="pill" style={{ color: error ? 'var(--st-failed)' : !counter && group.driftCount ? 'var(--st-retry)' : 'var(--tt-text)', fontVariantNumeric: 'tabular-nums', minWidth: '8ch', justifyContent: 'center' }}>
              {counter ?? (checking ? 'Carregando…' : group.driftCount === null ? 'Contagem indisponível' : `${group.driftCount} ${group.driftCount === 1 ? 'registro dessincronizado' : 'registros dessincronizados'}`)}
            </span>
          </span>
        </summary>
        <div style={{ padding: '0 20px 20px', borderTop: '1px solid var(--tt-border)' }}>
          {process?.toolTip && <p className="muted">{process.toolTip}</p>}
          {group.family && <p>{FAMILY_DIRECTION[group.key] ?? 'Catálogo'} · {group.family.totalCount} registros</p>}
          {status && <p>Situação do ambiente: {syncStatusLabel(status)}</p>}
          {group.family && <p>Situação do catálogo: {group.driftCount ? 'Pendente' : 'Sincronizado'}</p>}
          {error && <p role="alert" className="form-error" style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{error}</p>}
          {process && <PoButton className="btn-mini" disabled={busy || checking} onClick={() => onRun(process.key)}>Sincronizar arquivos deste grupo</PoButton>}
          {!!process?.targetPaths.length && <ul className="mono u-fs-12" style={{ overflowWrap: 'anywhere' }}>{process.targetPaths.map(path => <li key={path}>{path}</li>)}</ul>}
        </div>
      </details>
    })}
  </div>
}
