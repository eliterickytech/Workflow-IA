import type {
  ActivityDashboardDto,
  DashboardMetricsDto,
  TeamDashboardDto,
} from '../../types/api'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Sparkline, Gauge, HBars, StackedBars } from '../../components/charts/Charts'
import { RecentActivities } from './ActivityPanels'
import { fmtHm, colorForWorkflow, colorForIndex } from './format'
import { LiveExecutionsTable } from './LiveExecutionsTable'
import { PoKpiGrid } from '../../components/po/Layout'

// Rotulos do eixo X do grafico semanal (segunda -> domingo), alinhados ao array
// `counts[7]` que o backend devolve por usuario.
const WEEKDAYS = ['Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb', 'Dom']

export function OperationalView({
  metrics,
  team,
  activity,
  range,
  connected,
  onOpenExec,
}: {
  metrics: DashboardMetricsDto
  team?: TeamDashboardDto
  activity?: ActivityDashboardDto
  range: { from?: string; to?: string }
  connected: boolean
  onOpenExec: (id: string) => void
}) {
  const k = metrics.kpis
  const succTotal = k.completed + k.failed + k.cancelled
  const succPct = succTotal > 0 ? Math.round((100 * k.completed) / succTotal) : 0

  // KPIs do projeto ativo + o proprio usuario ("Concluídas · você"). Com fallback
  // zerado enquanto o /api/dashboard/team ainda nao carregou.
  const tk = team?.kpis
  const teamRunning = tk?.teamRunning ?? 0
  const teamCompleted = tk?.teamCompleted ?? 0
  const userCompleted = tk?.userCompleted ?? 0
  const teamTesting = tk?.teamTesting ?? 0

  const teamByWorkflow = team?.byWorkflow ?? []
  const completedByUser = team?.completedByUser ?? []
  const weekly = team?.weeklyCompletedByUser
  const weekSeries = (weekly?.series ?? []).map((s, i) => ({
    name: s.label,
    color: colorForIndex(i),
    values: s.counts,
  }))

  const timelineCounts = metrics.activityTimeline.map((p) => p.count)

  const weekRange = weekly
    ? (() => {
        const fmt = (d: Date) => `${d.getDate().toString().padStart(2, '0')}/${(d.getMonth() + 1).toString().padStart(2, '0')}`
        const start = new Date(weekly.weekStart)
        const end = new Date(start.getTime() + 6 * 86400000)
        return `· ${fmt(start)} a ${fmt(end)}`
      })()
    : undefined

  return (
    <>
      {/* ROW 1 — KPIs (do projeto ativo + usuario) */}
      <PoKpiGrid>
        <KpiCard icon="fa-bolt" className="brand kpi-hero">
          <div className="stat-kicker">Atividades em andamento · projeto</div>
          <div className="stat-value u-fs-40">{teamRunning}</div>
          <div className="stat-delta">projeto · auto-refresh 30s</div>
        </KpiCard>

        <StatCard kicker="Concluídas · projeto" value={String(teamCompleted)} sub="no período · projeto" icon="fa-circle-check" iconColor="var(--st-done)" />

        <StatCard kicker="Em testes · projeto" value={String(teamTesting)} sub="aguardando aprovação · projeto" icon="fa-vial" iconColor="var(--st-retry)" />

        <StatCard kicker="Concluídas · você" value={String(userCompleted)} sub="no período" icon="fa-user-check" iconColor="var(--wf-basic)" />

        <StatCard kicker="Tempo médio por atividade" value={fmtHm(k.avgTimeSeconds)} sub="execuções concluídas · projeto" icon="fa-stopwatch" iconColor="var(--wf-middle)">
          {timelineCounts.length >= 1 && (
            <div className="kpi-spark sm">
              <Sparkline data={timelineCounts.length === 1 ? [0, timelineCounts[0]] : timelineCounts} color="var(--wf-middle)" w={130} h={28} />
            </div>
          )}
        </StatCard>

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Taxa de sucesso · projeto</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={succPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{succPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{k.completed}</b>
                <small>concluídas</small>
              </div>
              <div>
                <b className="u-t-failed">{k.failed}</b>
                <small>falhas</small>
              </div>
              <div>
                <b className="u-t-cancel">{k.cancelled}</b>
                <small>canceladas</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </PoKpiGrid>

      {/* ROW 2 — comparativos (projeto) */}
      <div className="grid-2 mb20">
        <Panel title="Atividades por workflow" sub="· do projeto" tools>
          {teamByWorkflow.length === 0 ? (
            <div className="u-empty-cell">Nenhuma atividade neste projeto.</div>
          ) : (
            <>
              <HBars items={teamByWorkflow.map((w, i) => ({ name: w.label, value: w.count, color: colorForWorkflow(w.label, i) }))} unit="" />
              {(() => {
                const total = teamByWorkflow.reduce((s, w) => s + w.count, 0)
                const parts = teamByWorkflow.map((w) => `${w.label} ${Math.round((w.count / total) * 100)}%`).join(' · ')
                return <div className="panel-mini-foot">Total: {total} {total === 1 ? 'atividade' : 'atividades'} · {parts}</div>
              })()}
            </>
          )}
        </Panel>

        <Panel title="Issues concluídas por usuário" sub="· do projeto" tools>
          {completedByUser.length === 0 ? (
            <div className="u-empty-cell">Nenhuma issue concluída no período.</div>
          ) : (
            <HBars
              items={completedByUser.map((u, i) => ({
                name: u.displayName ?? u.email ?? u.userId.slice(0, 8),
                value: u.count,
                color: colorForIndex(i),
              }))}
              unit=""
            />
          )}
        </Panel>
      </div>

      <div className="grid-2-1 mb20">
        <Panel
          title="Concluídas na semana"
          sub={weekRange}
          tools
          actions={
            <span className="legend mini-legend">
              <span>por usuário · issues concluídas/dia</span>
            </span>
          }
        >
          {weekSeries.length === 0 ? (
            <div className="u-empty-cell">Nenhuma issue concluída no projeto nesta semana.</div>
          ) : (
            <>
              <StackedBars days={WEEKDAYS} series={weekSeries} />
              <div className="donut-legend" style={{ marginTop: 10 }}>
                {weekSeries.map((s, i) => (
                  <div className="legend-row" key={i}>
                    <span className="legend-dot" style={{ background: s.color }}></span>
                    <span className="legend-name">{s.name}</span>
                    <span className="legend-val">{s.values.reduce((a, b) => a + b, 0)}</span>
                  </div>
                ))}
              </div>
            </>
          )}
        </Panel>
        <Panel title="Últimas atividades" sub="· 5 mais recentes do projeto" tools>
          <RecentActivities items={activity?.recent ?? []} />
        </Panel>
      </div>

      {/* ROW 3 — todas as atividades do periodo, paginadas */}
      <LiveExecutionsTable range={range} connected={connected} onOpenExec={onOpenExec} />
    </>
  )
}
