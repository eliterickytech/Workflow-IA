import { PoBadge } from '../po/Controls'
// Widgets.tsx — shells reutilizaveis + badges de dominio. Portado de
// .ai/_shared/templates/portal-admin/portal/Widgets.jsx.
import type { CSSProperties, ReactNode } from 'react'
import type { ExecutionStatus } from '../../types/api'

// Permite chaves de CSS custom properties (--x) em inline styles.
type CSSVars = CSSProperties & Record<`--${string}`, string | number>

export { PoKpiCard as KpiCard, PoKpi as StatCard } from '../po/Kpi'

export function Panel({
  title,
  sub,
  tools,
  headColor,
  children,
  foot,
  noBody,
  actions,
  className = '',
}: {
  title?: ReactNode
  sub?: ReactNode
  tools?: boolean
  headColor?: string
  children?: ReactNode
  foot?: ReactNode
  noBody?: boolean
  actions?: ReactNode
  className?: string
}) {
  const headStyle: CSSProperties = headColor
    ? headColor === 'brand'
      ? { background: 'var(--brand-gradient)', color: '#fff', borderBottom: 'none' }
      : { background: headColor, color: '#fff', borderBottom: 'none' }
    : {}
  const titleCls = headColor ? 'panel-title on-color' : 'panel-title'
  return (
    <div className={`panel ${className}`}>
      {title && (
        <div className="panel-head" style={headStyle}>
          <span className={titleCls}>
            {title}
            {sub && <small className="panel-sub"> {sub}</small>}
          </span>
          {actions}
          {tools && !actions && (
            <span className="panel-tools">
              <i className="fa-solid fa-rotate-right" title="Atualizar"></i>
              <i className="fa-solid fa-expand" title="Expandir"></i>
            </span>
          )}
        </div>
      )}
      {noBody ? children : <div className="panel-body">{children}</div>}
      {foot && <div className="panel-foot">{foot}</div>}
    </div>
  )
}

export function ProgressItem({
  label,
  value,
  pct,
  color = 'var(--tt-primary)',
  sub,
}: {
  label: ReactNode
  value: ReactNode
  pct: number
  color?: string
  sub?: ReactNode
}) {
  return (
    <div className="prog-item">
      <div className="prog-top">
        <span className="prog-label">
          {label}
          {sub && <small className="prog-sub"> {sub}</small>}
        </span>
        <span className="prog-val">{value}</span>
      </div>
      <div className="prog-track">
        <span style={{ width: pct + '%', background: color }}></span>
      </div>
    </div>
  )
}

export function Pill({ children, color, soft }: { children: ReactNode; color?: string; soft?: boolean }) {
  const style: CSSProperties = color
    ? soft
      ? { background: 'transparent', color, border: `1px solid ${color}` }
      : { background: color, color: '#fff' }
    : {}
  return (
    <PoBadge className="pill" style={style}>
      {children}
    </PoBadge>
  )
}

const WF_META: Record<string, { c: string; label: string }> = {
  basic: { c: 'var(--wf-basic)', label: 'basic' },
  middle: { c: 'var(--wf-middle)', label: 'middle' },
  'sdd-simple': { c: 'var(--wf-sdd)', label: 'sdd-simple' },
}

export function WorkflowBadge({ wf }: { wf: string }) {
  const m = WF_META[wf] || { c: 'var(--fg3)', label: wf }
  return (
    <PoBadge className="wf-badge" style={{ '--wfc': m.c } as CSSVars}>
      <i className="fa-solid fa-diagram-project"></i>
      {m.label}
    </PoBadge>
  )
}

const ST_META: Record<string, { c: string; icon: string; label: string; spin?: boolean }> = {
  Running: { c: 'var(--st-running)', icon: 'fa-circle-notch', label: 'Em execução', spin: true },
  Completed: { c: 'var(--st-done)', icon: 'fa-circle-check', label: 'Finalizado' },
  Failed: { c: 'var(--st-failed)', icon: 'fa-circle-xmark', label: 'Falhou' },
  Cancelled: { c: 'var(--st-cancel)', icon: 'fa-ban', label: 'Cancelado' },
  Pending: { c: 'var(--fg3)', icon: 'fa-clock', label: 'Pendente' },
  Queued: { c: 'var(--st-running)', icon: 'fa-list-ol', label: 'Na fila' },
  AwaitingApproval: { c: 'var(--st-running)', icon: 'fa-hourglass-half', label: 'Aguardando aprovação' },
  AwaitingClosure: { c: 'var(--st-running)', icon: 'fa-flag-checkered', label: 'Aguardando fechamento' },
  Rejected: { c: 'var(--st-failed)', icon: 'fa-thumbs-down', label: 'Rejeitado' },
}

export function StatusBadge(
  { status, lg, isQueued }: { status: ExecutionStatus | string; lg?: boolean; isQueued?: boolean },
) {
  const key = isQueued ? 'Queued' : status
  const m = ST_META[key] || ST_META.Pending
  return (
    <PoBadge className={`st-badge${lg ? ' lg' : ''}`} style={{ '--stc': m.c } as CSSVars}>
      <i className={`fa-solid ${m.icon}${m.spin ? ' fa-spin' : ''}`}></i>
      {m.label}
    </PoBadge>
  )
}
