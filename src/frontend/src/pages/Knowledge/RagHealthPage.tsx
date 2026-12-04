import { PoBreadcrumb, PoButton, PoButtonGroup } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Gauge } from '../../components/charts/Charts'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { laneColor, useKnowledgeHealth, useReindexAll } from '../../hooks/useKnowledgeAdmin'
import type { SourceCoverageDto } from '../../types/api'
import '../../styles/knowledge.css'

const fmtDate = (iso?: string | null) =>
  iso ? new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' }) : '—'

const fmtN = (n: number) => n.toLocaleString('pt-BR')

const fmtPct = (n: number) => `${n.toLocaleString('pt-BR')}%`

/** 47612 -> "47,6k". */
const fmtCompact = (n: number) =>
  n >= 1000 ? `${(n / 1000).toLocaleString('pt-BR', { maximumFractionDigits: 1 })}k` : fmtN(n)

/** Explicação simples de cada categoria/lane (tooltip da cobertura por fonte). */
const CATEGORY_EXPLAIN: Record<string, string> = {
  'activity-outputs':
    'Saídas das atividades executadas pelos agentes (specs, planos, relatórios executivos e lições aprendidas) gravadas em data/hr-peoplebudget/out. É a memória do que já foi feito.',
  project_instructions:
    'Instruções técnicas por subprojeto (.ai/hr-peoplebudget/stack): stack, convenções e regras de arquitetura que os agentes seguem ao implementar.',
  agent_instructions:
    'Instruções de cada papel de agente (.ai/_shared/instructions): o que o Developer, Architect, Reviewer etc. devem fazer.',
  ai_config:
    'Configuração do harness (.ai), incluindo workflows e documentos de bootstrap dos agentes.',
  business_rules:
    'Regras de negócio do produto (documentos de referência da gestão orçamentária): rateios, encargos, premissas.',
  general_docs:
    'Documentação geral do repositório (docs/): guias de execução, arquitetura e apoio.',
  'ecosystem-seed':
    'Seed inicial do ecossistema: resumos dos módulos gravados direto no índice (sem arquivo de origem).',
}

const sourceTooltip = (s: SourceCoverageDto): string => {
  const parts: string[] = []
  if (s.category) parts.push(`${s.category}: ${CATEGORY_EXPLAIN[s.category] ?? s.description ?? ''}`)
  else if (s.description) parts.push(s.description)
  parts.push(`${fmtN(s.indexedFiles)} de ${fmtN(s.eligibleFiles)} arquivos elegíveis indexados.`)
  parts.push('Clique para ver os documentos da categoria.')
  return parts.filter(Boolean).join('\n')
}

/** Abaixo disso a fonte entra no alerta "precisa de atenção". */
const ATTENTION_PCT = 50
/** A partir disso a fonte conta como completa. */
const COMPLETE_PCT = 90

/** Cor da barra/ícone pela cobertura: verde completa, laranja parcial, vermelho vazia. */
const pctColor = (pct: number) =>
  pct >= COMPLETE_PCT ? 'var(--st-done)' : pct > 0 ? 'var(--st-retry)' : 'var(--st-failed)'

type CoverageFilter = 'Todas' | 'Precisam de atenção' | 'Completas'
const COVERAGE_FILTERS: CoverageFilter[] = ['Todas', 'Precisam de atenção', 'Completas']

const matchesFilter = (s: SourceCoverageDto, f: CoverageFilter) =>
  f === 'Todas' ? true : f === 'Completas' ? s.pct >= COMPLETE_PCT : s.pct < ATTENTION_PCT

/**
 * Saúde do Índice — visão geral do conhecimento (RAG): KPIs (cobertura, uso,
 * hit rate, volume, fontes), alerta de fontes com atenção, cobertura por fonte
 * (filtrável) e top 5 documentos mais usados (hits 30d).
 */
export function RagHealthPage() {
  const nav = useNavigate()
  const { data, isLoading, isError } = useKnowledgeHealth()
  const reindex = useReindexAll()
  const confirm = useConfirm()
  const toast = useToast()
  const [filter, setFilter] = useState<CoverageFilter>('Todas')

  const sources = useMemo(() => data?.sourceCoverage ?? [], [data])

  const attention = useMemo(
    () => sources.filter((s) => s.pct < ATTENTION_PCT).map((s) => s.name).filter((v, i, a) => a.indexOf(v) === i),
    [sources],
  )

  const split = useMemo(() => {
    const complete = sources.filter((s) => s.pct >= COMPLETE_PCT).length
    const empty = sources.filter((s) => s.pct <= 0).length
    return {
      complete,
      partial: sources.length - complete - empty,
      empty,
      completePct: sources.length > 0 ? Math.round((100 * complete) / sources.length) : 0,
    }
  }, [sources])

  const rows = useMemo(() => sources.filter((s) => matchesFilter(s, filter)), [sources, filter])

  const onReindex = async () => {
    const ok = await confirm({
      title: 'Reindexar tudo?',
      message: <>Todo o conhecimento (<b>documentos + código</b>) será reindexado. A operação pode levar alguns minutos.</>,
      confirmLabel: 'Reindexar',
      cancelLabel: 'Cancelar',
      tone: 'warn',
    })
    if (!ok) return
    reindex.mutate(undefined, {
      onSuccess: () => toast.success('Reindexação concluída', 'Documentos e código foram reindexados.'),
      onError: () => toast.error('Falha ao reindexar', 'Tente novamente em instantes.'),
    })
  }

  const openCategory = (s: SourceCoverageDto) =>
    nav(s.category ? `/rag_documents?category=${encodeURIComponent(s.category)}` : '/rag_documents')

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Conhecimento</li>
          <li>Saúde do Índice</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Saúde do Índice</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            <div className="page-head-meta">
              <i className="fa-solid fa-rotate"></i> Última indexação completa: <b>{fmtDate(data?.lastIndexedAt)}</b>
            </div>
            <PoButton className="btn-mini brand" onClick={() => void onReindex()} disabled={reindex.isPending}>
              {reindex.isPending
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Reindexando…</>
                : <><i className="fa-solid fa-bolt"></i> Reindexar tudo</>}
            </PoButton>
          </div>
        </div>
      </div>

      {isLoading && <div className="u-empty-cell">Carregando…</div>}
      {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar a saúde do índice. A API do RAG está no ar?</div>}

      {data && (
        <>
          <div className="kpi-row">
            <KpiCard icon="fa-database" className="brand kpi-hero">
              <div className="stat-kicker">Cobertura de indexação</div>
              <div className="stat-value u-fs-40">{fmtPct(data.coveragePct)}</div>
              <div className="stat-delta">{fmtN(data.indexedFiles)} de {fmtN(data.eligibleFiles)} arquivos elegíveis</div>
            </KpiCard>

            <StatCard
              kicker="Uso do índice · 30d"
              value={fmtPct(data.usagePct)}
              sub={`${fmtN(data.retrievedDistinct)} de ${fmtN(data.indexedFiles)} fontes recuperadas ≥ 1x`}
              icon="fa-magnifying-glass-chart"
              iconColor="var(--wf-middle)"
            />

            <StatCard
              kicker="Hit rate das buscas"
              value={data.hitRatePct != null ? fmtPct(data.hitRatePct) : '—'}
              sub={`similaridade ≥ 0,75 · ${fmtN(data.queryCount)} consultas`}
              icon="fa-bullseye"
              iconColor="var(--tt-primary)"
            />

            <StatCard
              kicker="Volume indexado"
              value={fmtCompact(data.totalDocuments)}
              sub={`chunks · embeddings ${data.embeddingDims}D`}
              icon="fa-cubes"
              iconColor="var(--blue)"
            />

            <StatCard
              kicker="Fontes"
              value={fmtN(data.totalSources)}
              sub={attention.length > 0
                ? `${attention.length} com cobertura abaixo de ${ATTENTION_PCT}%`
                : 'nenhuma precisa de atenção'}
              icon="fa-folder-tree"
              iconColor={attention.length > 0 ? 'var(--st-retry)' : 'var(--st-done)'}
            />

            <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
              <div className="stat-kicker">Fontes completas</div>
              <div className="kpi-donut-row">
                <div className="gauge-wrap">
                  <Gauge value={split.completePct} size={84} thickness={11} color="var(--st-done)" />
                  <div className="gauge-center">
                    <b>{split.completePct}%</b>
                  </div>
                </div>
                <div className="kpi-donut-meta">
                  <div>
                    <b className="u-t-done">{split.complete}</b>
                    <small>≥ {COMPLETE_PCT}%</small>
                  </div>
                  <div>
                    <b className="u-t-retry">{split.partial}</b>
                    <small>parciais</small>
                  </div>
                  <div>
                    <b className="u-t-failed">{split.empty}</b>
                    <small>sem arquivo indexado</small>
                  </div>
                </div>
              </div>
            </KpiCard>
          </div>

          {attention.length > 0 && (
            <div className="kb-alert">
              <i className="fa-solid fa-triangle-exclamation"></i>
              <span>
                <b>{attention.length} fonte{attention.length > 1 ? 's' : ''} precisa{attention.length > 1 ? 'm' : ''} de atenção:</b>{' '}
                {attention.slice(0, 4).join(' · ')}{attention.length > 4 ? ` · +${attention.length - 4}` : ''}
              </span>
              <PoButton className="btn-mini ghost" onClick={() => nav('/rag_folders')}>Ver fontes</PoButton>
            </div>
          )}

          <div className="kb-health-grid">
            <Panel
              title="Cobertura por fonte"
              sub={`· ${rows.length} de ${sources.length} fontes`}
              actions={
                <PoButtonGroup className="u-row u-gap-6 u-wrap" role="group" aria-label="Filtrar por cobertura">
                  {COVERAGE_FILTERS.map((f) => (
                    <PoButton
                      key={f}
                      type="button"
                      className={`chip${filter === f ? ' chip-on' : ''}`}
                      onClick={() => setFilter(f)}
                    >
                      {filter === f && <i className="fa-solid fa-check"></i>} {f}
                    </PoButton>
                  ))}
                </PoButtonGroup>
              }
            >
              <div className="table-wrap">
                <PoTable className="rt-table">
                  <thead>
                    <tr>
                      <th>Fonte</th>
                      <th>Categoria</th>
                      <th className="ta-r">Indexados</th>
                      <th className="ta-r">Elegíveis</th>
                      <th>Cobertura</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((s) => (
                      <tr key={s.name} className="u-pointer" title={sourceTooltip(s)} onClick={() => openCategory(s)}>
                        <td>
                          <span className="kb-path mono">
                            <i className="fa-solid fa-folder-tree" style={{ color: pctColor(s.pct) }}></i>{s.name}
                          </span>
                        </td>
                        <td>
                          {s.category
                            ? <span className="kb-type" style={{ '--tc': laneColor(s.category) } as React.CSSProperties}>{s.category}</span>
                            : <span className="muted">—</span>}
                        </td>
                        <td className="ta-r mono">{fmtN(s.indexedFiles)}</td>
                        <td className="ta-r mono muted">{fmtN(s.eligibleFiles)}</td>
                        <td>
                          <div className="kb-bar-wrap">
                            <div className="kb-bar">
                              <span style={{ width: `${Math.max(2, s.pct)}%`, background: pctColor(s.pct) }} />
                            </div>
                            <small>{Math.round(s.pct)}%</small>
                          </div>
                        </td>
                      </tr>
                    ))}
                    {rows.length === 0 && (
                      <tr>
                        <td colSpan={5}>
                          <div className="empty-state">
                            <i className="fa-solid fa-folder-open"></i>
                            {sources.length === 0 ? 'Nenhuma fonte cadastrada.' : 'Nenhuma fonte neste filtro.'}
                          </div>
                        </td>
                      </tr>
                    )}
                  </tbody>
                </PoTable>
              </div>
              <div className="form-hint" style={{ marginTop: 10 }}>
                <i className="fa-solid fa-circle-info"></i> Cobertura = arquivos indexados ÷ arquivos elegíveis da pasta
                (extensões e padrões da fonte). Abaixo de {ATTENTION_PCT}% a fonte precisa de atenção. Clique numa fonte
                para ver os documentos da categoria.
              </div>
            </Panel>

            <div className="kb-side-col">
              <Panel title="Top 5 documentos mais usados" sub="· hits em 30 dias">
                {data.topDocuments.length === 0 ? (
                  <div className="kb-dead-hint muted">
                    <i className="fa-solid fa-circle-info"></i>
                    Sem consultas registradas nos últimos 30 dias — os hits passam a contar a partir de agora
                    (buscas do RAG e do Pergunte para IA).
                  </div>
                ) : (
                  <div className="kb-top-list">
                    {data.topDocuments.map((t) => {
                      const max = data.topDocuments[0]?.count || 1
                      return (
                        <div className="kb-top-row" key={t.label} title={t.label}>
                          <span className="kb-top-title">{t.label}</span>
                          <div className="kb-top-bar">
                            <span style={{ width: `${Math.max(4, (t.count / max) * 100)}%` }} />
                          </div>
                          <b>{fmtN(t.count)}</b>
                        </div>
                      )
                    })}
                  </div>
                )}
              </Panel>
            </div>
          </div>
        </>
      )}
    </div>
  )
}
