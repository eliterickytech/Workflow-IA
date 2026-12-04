import { lazy, Suspense, useEffect, useState } from 'react'
import type { ApexOptions } from 'apexcharts'
import type { SprintPanelHealth } from '../../types/api'

const Chart = lazy(() => import('react-apexcharts'))
const labels: Record<SprintPanelHealth, string> = { onTrack: 'No ritmo', attention: 'Atenção', late: 'Atrasado' }
const colors: Record<SprintPanelHealth, string> = { onTrack: '--green', attention: '--orange', late: '--red' }
const percent = (value: number) => Math.max(0, Math.min(100, Number.isFinite(value) ? value : 0))
const format = (value: number) => value.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export function SprintGauge({ completedPercent, elapsedPercent, health, doneCount, totalCount }: {
  completedPercent: number; elapsedPercent: number; health: SprintPanelHealth; doneCount: number; totalCount: number
}) {
  const [theme, setTheme] = useState({ text: '#d9e0e7', track: '#414b52', color: '#00acac', font: 'inherit' })
  useEffect(() => {
    const refresh = () => {
      const style = getComputedStyle(document.documentElement)
      setTheme({ text: style.getPropertyValue('--fg1').trim() || '#d9e0e7',
        track: style.getPropertyValue('--border').trim() || '#414b52',
        color: style.getPropertyValue(colors[health]).trim() || '#00acac',
        font: getComputedStyle(document.body).fontFamily || 'inherit' })
    }
    refresh()
    const observer = new MutationObserver(refresh)
    observer.observe(document.documentElement, { attributes: true })
    observer.observe(document.body, { attributes: true })
    return () => observer.disconnect()
  }, [health])
  const pct = totalCount > 0 ? percent(completedPercent) : 0
  const options: ApexOptions = {
    chart: { type: 'gauge', background: 'transparent', foreColor: theme.text, fontFamily: theme.font,
      toolbar: { show: false }, animations: { enabled: false }, parentHeightOffset: 0 },
    colors: [theme.color],
    plotOptions: { radialBar: { startAngle: -90, endAngle: 90,
      hollow: { size: '65%' }, track: { background: theme.track, startAngle: -90, endAngle: 90, strokeWidth: '100%' },
      dataLabels: { show: false } } },
    stroke: { lineCap: 'round' }, labels: ['Issues concluídas'],
    grid: { padding: { top: 0, bottom: 0 } }, tooltip: { enabled: false },
  }
  return <div className="sp-gauge-wrap">
    <div className="sp-apex-gauge" role="img" aria-label={`${format(pct)}% das issues concluídas`}>
      <Suspense fallback={<div className="sp-empty-inline">Carregando gráfico…</div>}>
        <Chart type="gauge" height={280} width="100%" options={options} series={[pct]} />
      </Suspense>
      <span className="sp-gauge-percent" aria-hidden="true">{format(pct)}%</span>
    </div>
    <div className="sp-gauge-read">
      <div className="sp-gauge-verdict" style={{ color: theme.color }}>{totalCount > 0 ? labels[health] : 'Sem issues'}</div>
      <div className="sp-gauge-note">{doneCount} de {totalCount} issues concluídas · {Math.max(0, totalCount - doneCount)} em aberto</div>
    </div>
    {totalCount > 0 && <div className="sp-gauge-legend">
      <span>Issues concluídas: {format(pct)}%</span>
      <span>Período decorrido: {format(percent(elapsedPercent))}%</span>
    </div>}
  </div>
}
