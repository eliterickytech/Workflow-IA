import type { CSSProperties, ReactNode } from 'react'

export function PoKpiCard({
  icon,
  iconColor = 'var(--tt-primary)',
  className = '',
  children,
}: {
  icon: string
  iconColor?: string
  className?: string
  children: ReactNode
}) {
  return (
    <div
      className={`stat-card pbo-kpi ${className}`}
      style={{ '--kpi-color': iconColor } as CSSProperties}
    >
      <i className={`fa-solid ${icon} stat-ic`} aria-hidden="true" />
      {children}
    </div>
  )
}

export function PoKpi({
  kicker,
  value,
  sub,
  delta,
  up,
  icon,
  iconColor,
  brand,
  children,
}: {
  kicker: ReactNode
  value: ReactNode
  sub?: ReactNode
  delta?: ReactNode
  up?: boolean
  icon: string
  iconColor?: string
  brand?: boolean
  children?: ReactNode
}) {
  return (
    <PoKpiCard icon={icon} iconColor={iconColor} className={brand ? 'brand' : ''}>
      <div className="stat-main">
        <div className="stat-kicker">{kicker}</div>
        <div className="stat-value">{value}</div>
        {sub && <div className="stat-sub">{sub}</div>}
        {delta && (
          <div className={`stat-delta ${up ? 'up' : 'dn'}`}>
            <i className={`fa-solid fa-caret-${up ? 'up' : 'down'}`} aria-hidden="true" /> {delta}
          </div>
        )}
        {children}
      </div>
    </PoKpiCard>
  )
}
