// Charts.tsx — graficos em SVG inline (sem libs externas). Portado fielmente de
// .ai/_shared/templates/portal-admin/portal/Charts.jsx.
import { Fragment, useLayoutEffect, useRef, useState } from 'react'

// Mede a largura do elemento e reage a redimensionamento (para SVGs responsivos
// que precisam preencher o card sem distorcer via preserveAspectRatio).
function useElementWidth(fallback: number) {
  const ref = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(fallback)
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    const ro = new ResizeObserver((entries) => {
      const cw = entries[0]?.contentRect.width
      if (cw && cw > 0) setWidth(cw)
    })
    ro.observe(el)
    return () => ro.disconnect()
  }, [])
  return [ref, width] as const
}

function polyPath(values: number[], w: number, h: number, pad = 4): string {
  const max = Math.max(...values)
  const min = Math.min(...values)
  const rng = max - min || 1
  const step = (w - pad * 2) / (values.length - 1 || 1)
  return values
    .map((v, i) => {
      const x = pad + i * step
      const y = pad + (h - pad * 2) * (1 - (v - min) / rng)
      return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
    })
    .join(' ')
}

export function Sparkline({
  data,
  color = '#0c9abe',
  w = 120,
  h = 34,
  fill = true,
}: {
  data: number[]
  color?: string
  w?: number
  h?: number
  fill?: boolean
}) {
  if (!data.length) return null
  const d = polyPath(data, w, h)
  const id = 'sp' + Math.random().toString(36).slice(2, 7)
  return (
    <svg width={w} height={h} viewBox={`0 0 ${w} ${h}`} className="u-block" aria-hidden="true">
      <defs>
        <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor={color} stopOpacity="0.28" />
          <stop offset="1" stopColor={color} stopOpacity="0" />
        </linearGradient>
      </defs>
      {fill && <path d={`${d} L${w - 4},${h} L4,${h} Z`} fill={`url(#${id})`} />}
      <path d={d} fill="none" stroke={color} strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  )
}

// Grafico de dupla escala: eixo X = linha do tempo (datas), eixo Y esquerdo =
// atividades/dia (area azul), eixo Y direito = custo USD (linha tracejada laranja).
// Grafico de dupla escala: eixo X = linha do tempo, eixo Y esquerdo =
// atividades (area azul), eixo Y direito = custo USD (linha tracejada laranja).
// `ghostCounts` (opcional) desenha a serie de atividades de um periodo anterior
// como linha fantasma cinza para comparativo. `labels` substitui os rotulos do
// eixo X (ex.: dias da semana); na ausencia, usa `days` (datas ISO) formatadas.
export function DualAxisChart({
  counts,
  costs,
  days = [],
  labels,
  ghostCounts,
  h = 260,
}: {
  counts: number[]
  costs: number[]
  days?: string[]
  labels?: string[]
  ghostCounts?: number[]
  h?: number
}) {
  const [wrapRef, measured] = useElementWidth(720)
  if (!counts.length) return null
  const w = Math.max(320, measured) // largura real do card (responsivo)

  const mL = 40 // margem esquerda (eixo Y atividades)
  const mR = 56 // margem direita (eixo Y custo)
  const mT = 12 // margem topo
  const mB = 28 // margem inferior (eixo X datas)
  const iw = w - mL - mR // largura util
  const ih = h - mT - mB // altura util

  const n = counts.length
  const stepX = iw / (n - 1 || 1)
  const xAt = (i: number) => mL + i * stepX

  const ghost = ghostCounts ?? []
  const maxCount = Math.max(1, ...counts, ...ghost)
  const maxCost = Math.max(0.0001, ...costs)
  const yCount = (v: number) => mT + ih * (1 - v / maxCount)
  const yCost = (v: number) => mT + ih * (1 - v / maxCost)

  const line = (vals: number[], y: (v: number) => number) =>
    vals.map((v, i) => `${i === 0 ? 'M' : 'L'}${xAt(i).toFixed(1)},${y(v).toFixed(1)}`).join(' ')

  const countPath = line(counts, yCount)
  const costPath = line(costs.length ? costs : counts.map(() => 0), yCost)
  const ghostPath = ghost.length ? line(ghost, yCount) : ''
  const id = 'dac' + Math.random().toString(36).slice(2, 6)

  const ticks = [0, 0.25, 0.5, 0.75, 1]
  const fmtCost = (v: number) => '$' + (v >= 1000 ? (v / 1000).toFixed(1) + 'k' : v.toFixed(2))
  const fmtDay = (iso: string) => {
    const d = new Date(iso)
    return isNaN(+d) ? '' : `${d.getDate().toString().padStart(2, '0')}/${(d.getMonth() + 1).toString().padStart(2, '0')}`
  }
  const xLabels = labels ?? days.map(fmtDay)
  const labelEvery = labels ? 1 : Math.max(1, Math.ceil(n / 8))

  return (
    <div ref={wrapRef} className="u-w-full">
    <svg width="100%" height={h} viewBox={`0 0 ${w} ${h}`} preserveAspectRatio="none" className="u-block" aria-hidden="true">
      <defs>
        <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#0c9abe" stopOpacity="0.22" />
          <stop offset="1" stopColor="#0c9abe" stopOpacity="0" />
        </linearGradient>
      </defs>

      {/* gridlines + eixos Y (esq=atividades, dir=custo) */}
      {ticks.map((t, i) => {
        const y = mT + ih * t
        return (
          <g key={i}>
            <line x1={mL} x2={mL + iw} y1={y} y2={y} stroke="rgba(140,150,160,.16)" strokeWidth="1" />
            <text x={mL - 6} y={y + 3} textAnchor="end" fontSize="9" fill="var(--fg3)">
              {Math.round(maxCount * (1 - t))}
            </text>
            <text x={mL + iw + 6} y={y + 3} textAnchor="start" fontSize="9" fill="#f59c1a">
              {fmtCost(maxCost * (1 - t))}
            </text>
          </g>
        )
      })}

      {/* serie fantasma (periodo anterior) — atras de tudo */}
      {ghostPath && (
        <path d={ghostPath} fill="none" stroke="rgba(150,160,170,.65)" strokeWidth="1.5" strokeDasharray="3 3" strokeLinecap="round" strokeLinejoin="round" />
      )}

      {/* serie atividades (area + linha) */}
      <path d={`${countPath} L${xAt(n - 1).toFixed(1)},${mT + ih} L${xAt(0).toFixed(1)},${mT + ih} Z`} fill={`url(#${id})`} />
      <path d={countPath} fill="none" stroke="#0c9abe" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />

      {/* serie custo (linha tracejada) */}
      <path d={costPath} fill="none" stroke="#f59c1a" strokeWidth="2" strokeDasharray="5 4" strokeLinecap="round" strokeLinejoin="round" />

      {/* baseline do eixo X */}
      <line x1={mL} x2={mL + iw} y1={mT + ih} y2={mT + ih} stroke="rgba(140,150,160,.3)" strokeWidth="1" />

      {/* rotulos do eixo X */}
      {xLabels.map((lbl, i) =>
        i % labelEvery === 0 ? (
          <text key={i} x={xAt(i)} y={h - 9} textAnchor="middle" fontSize="9" fill="var(--fg3)">
            {lbl}
          </text>
        ) : null,
      )}
    </svg>
    </div>
  )
}

export interface DonutSegment {
  label?: string
  value: number
  color: string
}

export function Donut({ segments, size = 150, thickness = 26 }: { segments: DonutSegment[]; size?: number; thickness?: number }) {
  const total = segments.reduce((a, s) => a + s.value, 0) || 1
  const r = (size - thickness) / 2
  const c = 2 * Math.PI * r
  let acc = 0
  return (
    <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true">
      <g transform={`translate(${size / 2},${size / 2}) rotate(-90)`}>
        <circle r={r} fill="none" stroke="rgba(140,150,160,.18)" strokeWidth={thickness} />
        {segments.map((s, i) => {
          const frac = s.value / total
          const dash = `${frac * c} ${c}`
          const off = -acc * c
          acc += frac
          return (
            <circle key={i} r={r} fill="none" stroke={s.color} strokeWidth={thickness} strokeDasharray={dash} strokeDashoffset={off} strokeLinecap="butt" />
          )
        })}
      </g>
    </svg>
  )
}

export function Gauge({
  value,
  size = 130,
  thickness = 16,
  color = '#0c9abe',
  track = 'rgba(140,150,160,.18)',
}: {
  value: number
  size?: number
  thickness?: number
  color?: string
  track?: string
}) {
  const r = (size - thickness) / 2
  const c = 2 * Math.PI * r
  return (
    <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true">
      <g transform={`translate(${size / 2},${size / 2}) rotate(-90)`}>
        <circle r={r} fill="none" stroke={track} strokeWidth={thickness} />
        <circle r={r} fill="none" stroke={color} strokeWidth={thickness} strokeLinecap="round" strokeDasharray={`${(value / 100) * c} ${c}`} />
      </g>
    </svg>
  )
}

export interface HBarItem {
  name: string
  value: number
  color?: string
}

export function HBars({ items, unit = '', max, money }: { items: HBarItem[]; unit?: string; max?: number; money?: boolean }) {
  const m = max || Math.max(1, ...items.map((i) => i.value))
  const fmt = (v: number) => (money ? '$' + v.toFixed(2) : v + unit)
  return (
    <div className="hbars">
      {items.map((it, i) => (
        <div className="hbar-row" key={i}>
          <div className="hbar-label" title={it.name}>
            {it.name}
          </div>
          <div className="hbar-track">
            <span style={{ width: (it.value / m) * 100 + '%', background: it.color || 'var(--tt-primary)' }}></span>
          </div>
          <div className="hbar-val">{fmt(it.value)}</div>
        </div>
      ))}
    </div>
  )
}

export interface GroupedHBarSeries {
  key: string
  name: string
  color: string
}

export interface GroupedHBarGroup {
  label: string
  /** Texto completo para o tooltip, quando o rotulo e cortado. */
  title?: string
  /** Um valor por serie, alinhado a `series`. */
  values: number[]
}

// Barras agrupadas na mesma escala, com valores ao lado e legenda abaixo.
export function GroupedHBars({
  groups,
  series,
  fmtValue = (v: number) => String(v),
  max,
}: {
  groups: GroupedHBarGroup[]
  series: GroupedHBarSeries[]
  fmtValue?: (v: number) => string
  max?: number
}) {
  const [ref, containerWidth] = useElementWidth(640)
  const left = Math.max(116, ...groups.map((g) => g.label.length * 7 + 16))
  const right = Math.max(72, ...groups.flatMap((g) => g.values.map((v) => fmtValue(v).length * 7 + 16)))
  const width = Math.max(left + right + 100, containerWidth)
  const plotWidth = width - left - right
  const tickIntervals = width < 500 ? 2 : 4
  const largest = Math.max(1, max ?? 0, ...groups.flatMap((g) => g.values))
  const unit = [86_400_000, 3_600_000, 60_000, 1_000, 1].find((n) => largest >= n) ?? 1
  const magnitude = 10 ** Math.floor(Math.log10(largest / unit / 4)) * unit
  const step = Math.max(1, ([1, 2, 2.5, 5, 10].find((n) => n * magnitude >= largest / 4) ?? 10) * magnitude)
  const scaleMax = step * 4
  const barHeight = 14
  const barGap = 2
  const groupHeight = Math.max(40, series.length * (barHeight + barGap) + 12)
  const top = 6
  const baseline = top + groups.length * groupHeight
  return (
    <div className="ghbars" ref={ref}>
      <div className="ghbar-scroll">
        <svg width={width} height={baseline + 30} role="img" aria-label="Tempo de desenvolvimento por ISSUE">
          {groups.map((g, gi) => {
            const y = top + gi * groupHeight
            const barsTop = y + (groupHeight - series.length * (barHeight + barGap) + barGap) / 2
            return (
              <g key={gi}>
                <title>{g.title ?? g.label}</title>
                <line className="ghbar-grid" x1={left} x2={width - right} y1={y} y2={y} />
                <text className="ghbar-label" x={left - 12} y={y + groupHeight / 2} textAnchor="end" dominantBaseline="middle">{g.label}</text>
                {series.map((s, si) => {
                  const value = Math.max(0, g.values[si] ?? 0)
                  const barWidth = value / scaleMax * plotWidth
                  const barY = barsTop + si * (barHeight + barGap)
                  return (
                    <g key={s.key}>
                      <title>{`${s.name}: ${fmtValue(value)}`}</title>
                      <rect x={left} y={barY} width={barWidth} height={barHeight} fill={s.color} />
                      <text className="ghbar-value" x={left + barWidth + 6} y={barY + barHeight / 2} dominantBaseline="middle">{fmtValue(value)}</text>
                    </g>
                  )
                })}
              </g>
            )
          })}
          <line className="ghbar-axis" x1={left} x2={width - right} y1={baseline} y2={baseline} />
          {Array.from({ length: tickIntervals + 1 }, (_, i) => {
            const x = left + plotWidth * i / tickIntervals
            return (
              <g key={i}>
                <line className="ghbar-axis" x1={x} x2={x} y1={baseline} y2={baseline + 5} />
                <text className="ghbar-tick" x={x} y={baseline + 20} textAnchor="middle">{fmtValue(scaleMax * i / tickIntervals)}</text>
              </g>
            )
          })}
        </svg>
      </div>
      <div className="legend mini-legend ghbar-legend">
        {series.map((s) => (
          <span key={s.key}>
            <i style={{ background: s.color }}></i>
            {s.name}
          </span>
        ))}
      </div>
    </div>
  )
}

export interface StdBarDatum {
  label: string
  avg: number
  std: number
  color: string
}

export function StdBars({
  data,
  w = 320,
  h = 170,
  fmtValue = (s: number) => `${Math.floor(s / 60)}m${(s % 60).toString().padStart(2, '0')}`,
}: {
  data: StdBarDatum[]
  w?: number
  h?: number
  fmtValue?: (seconds: number) => string
}) {
  if (!data.length) return null
  const max = Math.max(...data.map((d) => d.avg + d.std)) * 1.1 || 1
  const gap = w / data.length
  const bw = gap * 0.42
  const y = (v: number) => h - 22 - (v / max) * (h - 32)
  return (
    <svg width="100%" height={h} viewBox={`0 0 ${w} ${h}`} aria-hidden="true">
      {data.map((d, i) => {
        const cx = i * gap + gap / 2
        const top = y(d.avg)
        return (
          <g key={i}>
            <rect x={cx - bw / 2} y={top} width={bw} height={h - 22 - top} rx="3" fill={d.color} opacity="0.9" />
            <line x1={cx} x2={cx} y1={y(d.avg + d.std)} y2={y(d.avg - d.std)} stroke="var(--fg2)" strokeWidth="1.5" />
            <line x1={cx - 6} x2={cx + 6} y1={y(d.avg + d.std)} y2={y(d.avg + d.std)} stroke="var(--fg2)" strokeWidth="1.5" />
            <line x1={cx - 6} x2={cx + 6} y1={y(d.avg - d.std)} y2={y(d.avg - d.std)} stroke="var(--fg2)" strokeWidth="1.5" />
            <text x={cx} y={top - 6} textAnchor="middle" fontSize="11" fontWeight="700" fill="var(--fg1)">
              {fmtValue(d.avg)}
            </text>
            <text x={cx} y={h - 6} textAnchor="middle" fontSize="10" fill="var(--fg3)">
              {d.label}
            </text>
          </g>
        )
      })}
    </svg>
  )
}

export interface HistogramBin {
  range: string
  count: number
}

export function Histogram({ bins, budgetIdx, w = 320, h = 170 }: { bins: HistogramBin[]; budgetIdx?: number; w?: number; h?: number }) {
  if (!bins.length) return null
  const max = Math.max(...bins.map((b) => b.count)) || 1
  const gap = w / bins.length
  const bw = gap * 0.66
  const y = (v: number) => h - 22 - (v / max) * (h - 30)
  return (
    <svg width="100%" height={h} viewBox={`0 0 ${w} ${h}`} aria-hidden="true">
      {budgetIdx != null && (
        <line x1={budgetIdx * gap} x2={budgetIdx * gap} y1="4" y2={h - 22} stroke="#ff5b57" strokeWidth="1.5" strokeDasharray="4 3" />
      )}
      {bins.map((b, i) => {
        const over = budgetIdx != null && i >= budgetIdx
        return (
          <g key={i}>
            <rect x={i * gap + (gap - bw) / 2} y={y(b.count)} width={bw} height={h - 22 - y(b.count)} rx="2" fill={over ? '#ff5b57' : '#0c9abe'} opacity={over ? 0.85 : 0.9} />
            <text x={i * gap + gap / 2} y={y(b.count) - 4} textAnchor="middle" fontSize="9" fontWeight="700" fill="var(--fg2)">
              {b.count}
            </text>
            <text x={i * gap + gap / 2} y={h - 6} textAnchor="middle" fontSize="8.5" fill="var(--fg3)">
              {b.range}
            </text>
          </g>
        )
      })}
    </svg>
  )
}

export interface StackSeries {
  name: string
  color: string
  /** Um valor por coluna/dia, alinhado a `days`. */
  values: number[]
}

// Barras empilhadas: X = colunas (ex.: dias da semana), cada barra empilha as
// series (ex.: usuarios). Y = soma das series naquele dia. Tooltip por segmento
// via <title>. Responsivo pela largura do card.
export function StackedBars({ days, series, h = 240 }: { days: string[]; series: StackSeries[]; h?: number }) {
  const [wrapRef, measured] = useElementWidth(640)
  const n = days.length
  if (!n) return null
  const w = Math.max(320, measured)
  const mL = 26
  const mR = 12
  const mT = 12
  const mB = 26
  const iw = w - mL - mR
  const ih = h - mT - mB
  const totals = days.map((_, di) => series.reduce((s, se) => s + (se.values[di] ?? 0), 0))
  const max = Math.max(1, ...totals)
  const gap = iw / n
  const bw = Math.min(46, gap * 0.6)
  const ticks = [0, 0.25, 0.5, 0.75, 1]
  return (
    <div ref={wrapRef} className="u-w-full">
      <svg width="100%" height={h} viewBox={`0 0 ${w} ${h}`} preserveAspectRatio="none" className="u-block">
        {ticks.map((t, i) => {
          const y = mT + ih * t
          return (
            <g key={i}>
              <line x1={mL} x2={mL + iw} y1={y} y2={y} stroke="rgba(140,150,160,.16)" strokeWidth="1" />
              <text x={mL - 6} y={y + 3} textAnchor="end" fontSize="9" fill="var(--fg3)">
                {Math.round(max * (1 - t))}
              </text>
            </g>
          )
        })}
        {days.map((lbl, di) => {
          const cx = mL + di * gap + gap / 2
          let top = mT + ih
          return (
            <g key={di}>
              {series.map((se, si) => {
                const v = se.values[di] ?? 0
                if (v <= 0) return null
                const segH = (v / max) * ih
                top -= segH
                return (
                  <rect key={si} x={cx - bw / 2} y={top} width={bw} height={segH} fill={se.color} rx="1">
                    <title>{`${se.name} · ${lbl}: ${v}`}</title>
                  </rect>
                )
              })}
              <text x={cx} y={h - 8} textAnchor="middle" fontSize="9" fill="var(--fg3)">
                {lbl}
              </text>
            </g>
          )
        })}
        <line x1={mL} x2={mL + iw} y1={mT + ih} y2={mT + ih} stroke="rgba(140,150,160,.3)" strokeWidth="1" />
      </svg>
    </div>
  )
}

export interface HeatmapRow {
  agent: string
  vals: number[]
}

export function Heatmap({ cols, rows }: { cols: string[]; rows: HeatmapRow[] }) {
  const max = Math.max(1, ...rows.flatMap((r) => r.vals))
  const cell = (v: number) => {
    const t = v / max
    return `rgba(255,91,87,${0.12 + t * 0.78})`
  }
  const gridTemplateColumns = `var(--hm-rowhead-w, 150px) repeat(${cols.length}, minmax(0, 1fr))`
  return (
    <div className="heatmap" style={{ gridTemplateColumns }}>
      <div className="hm-corner"></div>
      {cols.map((c, i) => (
        <div className="hm-colhead" key={i} title={c}>
          {c}
        </div>
      ))}
      {rows.map((r, ri) => (
        <Fragment key={ri}>
          <div className="hm-rowhead" title={r.agent}>
            {r.agent}
          </div>
          {r.vals.map((v, ci) => (
            <div className="hm-cell" key={ci} style={{ background: cell(v) }} title={`${r.agent} · ${cols[ci]}: ${v} ${v === 1 ? 'retry' : 'retries'}`}>
              <span style={{ color: v / max > 0.55 ? '#fff' : 'var(--fg1)' }}>{v}</span>
            </div>
          ))}
        </Fragment>
      ))}
    </div>
  )
}
