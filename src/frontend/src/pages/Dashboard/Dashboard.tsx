import { PoButtonGroup, PoButton, PoDateRange, PoBreadcrumb } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { MongoEfficiencyPanel } from './MongoEfficiencyPanel'
import { useNavigate } from 'react-router-dom'
import {
  useActivityDashboard,
  useDashboardMetrics,
  useTeamDashboard,
} from '../../hooks/useDashboard'
import { useOrchestratorRealtime } from '../../hooks/useOrchestratorRealtime'
import { OperationalView } from './OperationalView'

type Period = '30d' | '3m' | '6m' | 'year' | 'custom'

export interface DateRange {
  from?: string
  to?: string
}

const PERIODS: { key: Period; label: string }[] = [
  { key: '30d', label: '30 dias' },
  { key: '3m', label: '3 meses' },
  { key: '6m', label: '6 meses' },
  { key: 'year', label: 'Ano corrente' },
]

function startOfDay(d: Date): Date {
  const x = new Date(d)
  x.setHours(0, 0, 0, 0)
  return x
}

// Traduz o preset (ou o intervalo custom) para from/to em ISO, que o endpoint
// /api/dashboard/metrics ja aceita e aplica na agregacao das execucoes.
function computeRange(period: Period, customFrom: string, customTo: string): DateRange {
  const now = new Date()
  const f = new Date(now)
  switch (period) {
    case '30d':
      f.setDate(f.getDate() - 30)
      return { from: startOfDay(f).toISOString(), to: now.toISOString() }
    case '3m':
      f.setMonth(f.getMonth() - 3)
      return { from: startOfDay(f).toISOString(), to: now.toISOString() }
    case '6m':
      f.setMonth(f.getMonth() - 6)
      return { from: startOfDay(f).toISOString(), to: now.toISOString() }
    case 'year':
      return { from: new Date(now.getFullYear(), 0, 1).toISOString(), to: now.toISOString() }
    case 'custom':
      return {
        from: customFrom ? new Date(`${customFrom}T00:00:00`).toISOString() : undefined,
        to: customTo ? new Date(`${customTo}T23:59:59.999`).toISOString() : undefined,
      }
  }
}

function FilterBar({
  period,
  setPeriod,
  customFrom,
  customTo,
  setCustomFrom,
  setCustomTo,
}: {
  period: Period
  setPeriod: (p: Period) => void
  customFrom: string
  customTo: string
  setCustomFrom: (v: string) => void
  setCustomTo: (v: string) => void
}) {
  return (
    <div className="filterbar">
      <div className="fb-spacer"></div>
      <PoButtonGroup className="fb-group" role="group" aria-label="Período">
        {PERIODS.map((p) => (
          <PoButton
            key={p.key}
            className={`fb-seg${period === p.key ? ' active' : ''}`}
            onClick={() => setPeriod(p.key)}
          >
            {p.label}
          </PoButton>
        ))}
        <PoButton
          className={`fb-seg${period === 'custom' ? ' active' : ''}`}
          onClick={() => setPeriod('custom')}
        >
          <i className="fa-regular fa-calendar"></i> Custom
        </PoButton>
      </PoButtonGroup>
      {period === 'custom' && (
        <PoDateRange from={customFrom} to={customTo} onChange={({ from, to }) => { setCustomFrom(from); setCustomTo(to) }} />
      )}
    </div>
  )
}

export function Dashboard() {
  const [period, setPeriod] = useState<Period>('30d')
  const [customFrom, setCustomFrom] = useState('')
  const [customTo, setCustomTo] = useState('')
  const navigate = useNavigate()

  const range = useMemo(() => computeRange(period, customFrom, customTo), [period, customFrom, customTo])
  const metrics = useDashboardMetrics(range)
  const team = useTeamDashboard(range)
  const activity = useActivityDashboard()
  const connected = useOrchestratorRealtime()

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orchestrator</li>
          <li>Dashboard</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Painel</h1>
          <div className="page-head-meta">
            <i className="fa-regular fa-clock"></i> {metrics.isFetching ? 'atualizando…' : 'atualizado agora'}
          </div>
        </div>
      </div>

      <FilterBar
        period={period}
        setPeriod={setPeriod}
        customFrom={customFrom}
        customTo={customTo}
        setCustomFrom={setCustomFrom}
        setCustomTo={setCustomTo}
      />

      {metrics.isLoading && (
        <div className="page-loading">
          <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Carregando métricas…
        </div>
      )}

      {metrics.isError && (
        <div className="panel">
          <div className="panel-body">
            <div className="state-block">
              <i className="fa-solid fa-triangle-exclamation"></i>
              <b>Não foi possível carregar as métricas</b>
              <span>Verifique se a API do orquestrador está no ar.</span>
            </div>
          </div>
        </div>
      )}

      {metrics.data && (
        <OperationalView
          metrics={metrics.data}
          team={team.data}
          activity={activity.data}
          range={range}
          connected={connected}
          onOpenExec={(id) => navigate(`/executions/${id}`)}
        />
      )}
      {metrics.data && <MongoEfficiencyPanel range={range} />}
    </div>
  )
}
