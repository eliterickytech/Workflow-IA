import type { RecentActivity } from '../../types/api'
import { StatusBadge } from '../../components/widgets/Widgets'
import { colorForIndex } from './format'

// Lista das ultimas atividades cadastradas com o status atual.
export function RecentActivities({ items }: { items: RecentActivity[] }) {
  if (!items.length) {
    return <div className="panel-mini-foot">Nenhuma atividade cadastrada ainda.</div>
  }
  return (
    <div className="rank-list">
      {items.map((a, i) => (
        <div className="rank-row" key={i}>
          <span className="rank-av" style={{ background: colorForIndex(i) }}>
            {(a.code || a.title).slice(0, 2).toUpperCase()}
          </span>
          <span className="rank-name" title={a.title}>
            <b>{a.code}</b>
            {a.title ? ` · ${a.title}` : ''}
          </span>
          <StatusBadge status={a.status} />
        </div>
      ))}
    </div>
  )
}
