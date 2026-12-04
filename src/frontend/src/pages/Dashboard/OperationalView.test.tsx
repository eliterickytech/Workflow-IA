import { render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { ActivityDashboardDto, DashboardMetricsDto, TeamDashboardDto } from '../../types/api'
import { OperationalView } from './OperationalView'

vi.mock('./LiveExecutionsTable', () => ({
  LiveExecutionsTable: () => <div>grade do periodo</div>,
}))

function metrics(): DashboardMetricsDto {
  return {
    from: '2026-10-01T00:00:00Z',
    to: '2026-10-27T00:00:00Z',
    kpis: { running: 0, avgProgress: 0, costMonth: 0, prevMonthCostUsd: 0, tokensMonth: 0, avgTimeSeconds: 0, completed: 3, failed: 1, cancelled: 0 },
    byWorkflow: [],
    costByWorkflow: [],
    topCostAgents: [],
    topSlowAgents: [],
    avgCostAgents: [],
    activityTimeline: [],
    timePerWorkflow: [],
    executive: {
      roi: 0, throughput: 0, leadTimeHours: 0, costPerIssue: 0, adoption: [],
      roiBreakdown: { hoursEstimated: 0, hoursAiSpent: 0, hoursSaved: 0, hourCostUsd: 0, humanCostUsd: 0, aiCostUsd: 0, humanSupervisionCostUsd: 0, totalAiCostUsd: 0, netRoiUsd: 0 },
    },
  }
}

function team(): TeamDashboardDto {
  return {
    from: '2026-10-01T00:00:00Z',
    to: '2026-10-27T00:00:00Z',
    kpis: { teamRunning: 4, teamTesting: 2, teamCompleted: 7, userCompleted: 1 },
    byWorkflow: [],
    completedByUser: [],
    weeklyCompletedByUser: { weekStart: '2026-10-26T00:00:00Z', series: [] },
  }
}

const activity: ActivityDashboardDto = { byUser: [], recent: [] }

describe('OperationalView', () => {
  it('fala do projeto ativo e mantem "Concluidas · voce" do usuario', () => {
    render(<OperationalView metrics={metrics()} team={team()} activity={activity} range={{}} connected onOpenExec={() => {}} />)

    expect(screen.getByText('Atividades em andamento · projeto')).toBeInTheDocument()
    expect(screen.getByText('Concluídas · projeto')).toBeInTheDocument()
    expect(screen.getByText('Em testes · projeto')).toBeInTheDocument()
    expect(screen.getByText('Taxa de sucesso · projeto')).toBeInTheDocument()
    expect(screen.getByText('Concluídas · você')).toBeInTheDocument()
    expect(screen.getByText('· 5 mais recentes do projeto')).toBeInTheDocument()
    expect(screen.getByText('Nenhuma atividade neste projeto.')).toBeInTheDocument()
    expect(screen.queryByText(/squad/i)).not.toBeInTheDocument()
    expect(screen.queryByText(/· time/)).not.toBeInTheDocument()
  })

  it('nao mostra mais o grafico de retentativas por agente', () => {
    render(<OperationalView metrics={metrics()} team={team()} activity={activity} range={{}} connected onOpenExec={() => {}} />)

    expect(screen.queryByText('Retentativas por agente')).not.toBeInTheDocument()
    expect(screen.getByText('Atividades por workflow')).toBeInTheDocument()
    expect(screen.getByText('Issues concluídas por usuário')).toBeInTheDocument()
  })
})
