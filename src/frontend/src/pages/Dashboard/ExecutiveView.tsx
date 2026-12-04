import type { DashboardMetricsDto } from '../../types/api'
import { KpiCard, Panel, StatCard, ProgressItem } from '../../components/widgets/Widgets'
import { fmtUSD, colorForIndex } from './format'
import { PoKpiGrid } from '../../components/po/Layout'

export function ExecutiveView({ metrics }: { metrics: DashboardMetricsDto }) {
  const e = metrics.executive
  return (
    <>
      <div className="exec-banner">
        <i className="fa-solid fa-crown"></i>
        <div>
          <b>Visão Executiva</b>
          <span>KPIs agregados para a Diretoria de Tecnologia</span>
        </div>
      </div>
      <PoKpiGrid>
        <KpiCard icon="fa-arrow-trend-up" className="brand">
          <div className="stat-kicker">ROI estimado · período</div>
          <div className="stat-value u-fs-34">
            {fmtUSD(e.roiBreakdown.netRoiUsd)}
          </div>
          <div className="stat-delta">{e.roi}% sobre o custo IA</div>
        </KpiCard>
        <StatCard kicker="Throughput" value={e.throughput} sub="execuções concluídas" icon="fa-rocket" iconColor="var(--st-done)" />
        <StatCard kicker="Tempo lead médio" value={e.leadTimeHours + 'h'} sub="início → conclusão" icon="fa-hourglass-half" iconColor="var(--wf-basic)" />
        <StatCard kicker="Custo médio por execução" value={fmtUSD(e.costPerIssue)} sub="custo total ÷ concluídas" icon="fa-receipt" iconColor="var(--st-retry)" />
      </PoKpiGrid>

      <div className="grid-2-1">
        <Panel title="Adoção por equipe" sub="· execuções rodadas no workflow IA" tools>
          {e.adoption.length === 0 && <div className="panel-mini-foot">Sem dados de equipe nesta iteração.</div>}
          {e.adoption.map((s, i) => (
            <ProgressItem key={i} label={s.squad} value={`${s.count} execuções`} pct={s.pct} color={colorForIndex(i)} />
          ))}
        </Panel>
        <Panel title="ROI — composição" tools>
          <div className="roi-breakdown">
            <div className="roi-group-head">
              <i className="fa-solid fa-gear"></i> Parâmetros
            </div>
            <div className="roi-line">
              <span>Custo-hora humano</span>
              <b>{fmtUSD(e.roiBreakdown.hourCostUsd)}</b>
            </div>

            <div className="roi-group-head">
              <i className="fa-solid fa-user"></i> Humano (IH)
            </div>
            <div className="roi-line">
              <span>Horas estimadas (se feito manual)</span>
              <b>{e.roiBreakdown.hoursEstimated} h</b>
            </div>
            <div className="roi-line">
              <span>Horas de supervisão (1:1 da IA)</span>
              <b>{e.roiBreakdown.hoursAiSpent} h</b>
            </div>
            <div className="roi-line pos">
              <span>Custo humano (se feito manual)</span>
              <b>+ {fmtUSD(e.roiBreakdown.humanCostUsd)}</b>
            </div>
            <div className="roi-line neg">
              <span>Custo humano (supervisão IA)</span>
              <b>− {fmtUSD(e.roiBreakdown.humanSupervisionCostUsd)}</b>
            </div>

            <div className="roi-group-head">
              <i className="fa-solid fa-microchip"></i> IA (LLM)
            </div>
            <div className="roi-line">
              <span>Horas de operação</span>
              <b>{e.roiBreakdown.hoursAiSpent} h</b>
            </div>
            <div className="roi-line neg">
              <span>Custo de tokens</span>
              <b>− {fmtUSD(e.roiBreakdown.aiCostUsd)}</b>
            </div>

            <div className="roi-group-head">
              <i className="fa-solid fa-calculator"></i> Resultado
            </div>
            <div className={`roi-line ${e.roiBreakdown.hoursSaved >= 0 ? 'pos' : 'neg'}`}>
              <span>Horas humanas economizadas</span>
              <b>{e.roiBreakdown.hoursSaved} h</b>
            </div>
            <div className="roi-line neg">
              <span>Custo total operação (IA + IH)</span>
              <b>− {fmtUSD(e.roiBreakdown.totalAiCostUsd)}</b>
            </div>
            <div className="roi-line total">
              <span>ROI líquido</span>
              <b>{fmtUSD(e.roiBreakdown.netRoiUsd)}</b>
            </div>

            <div className="roi-note">
              <i className="fa-solid fa-sliders"></i> Custo-hora e baseline configuráveis em Configurações → ROI
            </div>
          </div>
        </Panel>
      </div>
    </>
  )
}
