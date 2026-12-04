import { PoTable } from '../../components/po/Table'
import { PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import { Panel, Pill, StatCard } from '../../components/widgets/Widgets'
import { PoKpiGrid } from '../../components/po/Layout'
import { Modal } from '../../components/ui/Modal'
import { SideDrawer } from '../../components/ui/SideDrawer'
import { useMongoEfficiency, useMongoReviewDetail } from '../../hooks/useMongoEfficiency'
import type { MongoComparison, MongoEfficiency, MongoQueryReview, MongoReview } from '../../hooks/useMongoEfficiency'
import { fmtDateTime } from './format'

const PAGE_SIZE = 10
const CHART_LIMIT = 12

/** Situacao da revisao: rotulo e cor nos mesmos tokens dos status do painel. */
const STATUS: Record<string, { label: string; color: string }> = {
  pending: { label: 'Pendente', color: 'var(--st-retry)' },
  completed: { label: 'Concluída', color: 'var(--st-done)' },
  'no-impact': { label: 'Sem impacto MongoDB', color: 'var(--fg3)' },
  blocked: { label: 'Bloqueada', color: 'var(--st-failed)' },
}
const statusOf = (s: string) => STATUS[s] ?? { label: s, color: 'var(--fg3)' }
const analyzed = (r: MongoReview) => r.specialistInvoked && ['completed', 'no-impact', 'blocked'].includes(r.status)
const percent = (value: number) => `${value.toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`
const milliseconds = (value: number | null) =>
  value === null ? 'Não medido' : `${value.toLocaleString('pt-BR', { maximumFractionDigits: 2 })} ms`
const gainColor = (gain: number) => (gain < 0 ? 'var(--st-failed)' : 'var(--st-done)')

const count = (value: number | null | undefined) =>
  value === null || value === undefined ? '—' : value.toLocaleString('pt-BR')

/** Trabalho comparavel do explain (mesmo ambiente, cenario e nReturned). */
const workOf = (c: MongoComparison | null | undefined) => (c?.work?.comparable ? c.work : null)
/** Ganho de latencia DEV em ms (antes - depois), so com comparacao de tempo confirmada. */
const latencyGainMs = (c: MongoComparison | null | undefined) =>
  c?.gainPercent != null && c.beforeMs != null && c.afterMs != null ? c.beforeMs - c.afterMs : null
const measuredQuery = (q: MongoQueryReview) => q.comparison?.gainPercent != null || workOf(q.comparison) !== null

/** Estagio de leitura do plano: COLLSCAN em vermelho, IXSCAN em verde. */
function StagePill({ stage }: { stage: string | null | undefined }) {
  if (!stage) return <span className="muted">—</span>
  const color = stage === 'COLLSCAN' ? 'var(--st-failed)' : stage === 'IXSCAN' ? 'var(--st-done)' : 'var(--fg3)'
  return (
    <Pill color={color} soft>
      {stage}
    </Pill>
  )
}

/** Estagio antes -> depois, quando a captura registrou o explain. */
function StageChange({ before, after }: { before: string | null | undefined; after: string | null | undefined }) {
  if (!before && !after) return <span className="muted">—</span>
  return (
    <span>
      <StagePill stage={before} /> <i className="fa-solid fa-arrow-right muted" aria-label="para"></i>{' '}
      <StagePill stage={after} />
    </span>
  )
}

/** Ganho de cada consulta medida (latencia DEV, documentos examinados e estagio), ou o motivo de nao haver ganho. */
function GainCell({ review }: { review: MongoReview }) {
  if (review.status === 'no-impact') return <span className="muted">Não se aplica</span>
  const queries = review.queries ?? []
  const measured = analyzed(review) && queries.some(measuredQuery)
  if (!measured) return <span className="muted">Não medido</span>
  return (
    <>
      {queries.map((q) => {
        const work = workOf(q.comparison)
        const latency = latencyGainMs(q.comparison)
        if (!measuredQuery(q))
          return (
            <div key={q.name} className="mono u-fs-12">
              {q.name}: <span className="muted">Não medido</span>
            </div>
          )
        return (
          <div key={q.name} className="mono u-fs-12">
            {q.name}:{' '}
            {work?.docsReductionPercent != null && (
              <b style={{ color: gainColor(work.docsReductionPercent) }} title="Redução de documentos examinados (explain)">
                docs {percent(work.docsReductionPercent)}
              </b>
            )}
            {work?.docsReductionPercent != null && latency !== null && ' · '}
            {latency !== null && (
              <span style={{ color: gainColor(latency) }} title="Ganho da mediana de latência em DEV">
                {milliseconds(latency)}
              </span>
            )}
            {work && (
              <div>
                <StageChange before={work.stageBefore} after={work.stageAfter} />
              </div>
            )}
          </div>
        )
      })}
    </>
  )
}

/** Estado da consulta sugerida: aplicada na entrega ou so recomendada. */
const CHANGE: Record<string, { label: string; color: string }> = {
  applied: { label: 'Aplicada', color: 'var(--st-done)' },
  recommended: { label: 'Só recomendada', color: 'var(--st-retry)' },
  blocked: { label: 'Bloqueia a entrega', color: 'var(--st-failed)' },
}

/** Coluna "Agente sugeriu mudanças?": regra calculada no servidor (hasSuggestion). */
function SuggestedCell({ review }: { review: MongoReview }) {
  if (review.hasSuggestion === true) return <Pill color="var(--st-done)" soft>Sim</Pill>
  if (review.hasSuggestion === false) return <Pill color="var(--fg3)" soft>Não</Pill>
  return <span className="muted">—</span>
}

/** Antes -> depois de documentos examinados e estagio, quando a consulta tem medicao do explain. */
function SuggestionMeasure({ query }: { query: MongoQueryReview }) {
  const work = query.comparison?.work
  if (!work) return null
  return (
    <div className="u-fs-12">
      <span className="muted">Docs examinados: </span>
      <span className="mono">
        {count(work.docsBefore)} → {count(work.docsAfter)}
      </span>
      {work.comparable && work.docsReductionPercent != null && (
        <b className="mono" style={{ color: gainColor(work.docsReductionPercent) }}>
          {' '}
          ({percent(work.docsReductionPercent)})
        </b>
      )}
      <div>
        <span className="muted">Estágio: </span>
        <StageChange before={work.stageBefore} after={work.stageAfter} />
      </div>
      {!work.comparable && <small className="muted block">{work.reason}</small>}
    </div>
  )
}

/**
 * Painel lateral "Ver sugestão": por consulta sugerida, o que está ruim, o que melhorar e por que fazer.
 * Revisões antigas sem problem/rationale usam o resumo da consulta e dizem que a justificativa não foi registrada.
 */
function MongoSuggestionDrawer({ review, onClose }: { review: MongoReview; onClose: () => void }) {
  const queries = (review.queries ?? []).filter((q) => q.isSuggestion)
  return (
    <SideDrawer
      ariaLabel={`Sugestões MongoDB de ${review.issue}`}
      onClose={onClose}
      head={
        <div className="drawer-head-meta">
          <b>
            <i className="fa-solid fa-database"></i> Sugestões do especialista MongoDB
          </b>
          <small className="muted">
            {review.issue} · {review.repository}
          </small>
        </div>
      }
    >
      <div className="drawer-scroll">
        {queries.map((q) => {
          const change = CHANGE[q.changeStatus] ?? { label: q.changeStatus, color: 'var(--fg3)' }
          const problem = q.problem?.trim() || q.summary?.trim()
          return (
            <section key={q.name} className="mongo-suggestion" aria-label={`Consulta ${q.name}`}>
              <div className="mongo-suggestion-head">
                <b className="mono">{q.name}</b>
                <small className="muted mono">{q.collection}</small>
                <Pill color={change.color} soft>{change.label}</Pill>
              </div>
              <div className="exec-drawer-section">O que está ruim</div>
              <p>{problem || <span className="muted">Problema não registrado pelo especialista</span>}</p>
              <div className="exec-drawer-section">O que melhorar</div>
              <p>{q.recommendation}</p>
              <div className="exec-drawer-section">Por que fazer</div>
              <p>{q.rationale?.trim() || <span className="muted">Justificativa não registrada pelo especialista</span>}</p>
              <SuggestionMeasure query={q} />
            </section>
          )
        })}
      </div>
    </SideDrawer>
  )
}

/**
 * Conteudo do painel "Eficiencia MongoDB" do Painel Workflow: resumo, ganho por consulta
 * medida (barra verde = reducao, vermelha = regressao) e a grade paginada das revisoes.
 * Sem comparacao antes/depois confirmada, o ganho aparece como "Nao medido", nunca 0%.
 */
export function MongoEfficiencyContent({ data, onDetail }: { data: MongoEfficiency; onDetail: (id: string) => void }) {
  const [page, setPage] = useState(1)
  const [suggestion, setSuggestion] = useState<MongoReview | null>(null)
  type Bar = { review: MongoReview; query: MongoQueryReview; gain: number; metric: 'docs' | 'latency' }
  const measured = data.items.filter(analyzed).flatMap((r) =>
    (r.queries ?? []).flatMap((q): Bar[] => {
      const docs = workOf(q.comparison)?.docsReductionPercent
      if (docs != null) return [{ review: r, query: q, gain: docs, metric: 'docs' }]
      return q.comparison?.comparable && q.comparison.gainPercent != null
        ? [{ review: r, query: q, gain: q.comparison.gainPercent, metric: 'latency' }]
        : []
    }),
  )
  const chart = measured.slice(0, CHART_LIMIT)
  const metrics = new Set(chart.map((v) => v.metric))
  const legend =
    metrics.has('docs') && metrics.has('latency')
      ? 'Barras: redução de documentos examinados (explain) quando houver; senão, redução da mediana de latência em DEV.'
      : metrics.has('docs')
        ? 'Barras: redução de documentos examinados (explain executionStats).'
        : 'Barras: redução da mediana de latência em DEV (sem explain comparável).'
  const scale = Math.max(100, ...chart.map((v) => Math.abs(v.gain)))

  const totalPages = Math.max(1, Math.ceil(data.items.length / PAGE_SIZE))
  const current = Math.min(page, totalPages)
  const rows = data.items.slice((current - 1) * PAGE_SIZE, current * PAGE_SIZE)
  const first = Math.max(1, Math.min(current - 2, totalPages - 4))
  const pages = Array.from({ length: Math.min(5, totalPages) }, (_, i) => first + i)

  return (
    <>
      <PoKpiGrid>
        <StatCard
          kicker="Entregas analisadas"
          value={`${data.analyzed} de ${data.total}`}
          sub="Entregas com parecer do especialista"
          icon="fa-clipboard-check"
          iconColor="var(--tt-primary)"
        />
        <StatCard
          kicker="Consultas medidas"
          value={data.measured}
          sub="Comparações antes e depois confirmadas"
          icon="fa-database"
          iconColor="var(--st-running)"
        />
        <StatCard
          kicker="Ganho de trabalho comprovado"
          value={data.workProven ?? 0}
          sub="Consultas com melhoria comprovada"
          icon="fa-arrow-trend-up"
          iconColor="var(--st-done)"
        />
        <StatCard
          kicker="Regressões"
          value={data.regressions}
          sub="Consultas com piora nas medições"
          icon="fa-triangle-exclamation"
          iconColor={data.regressions > 0 ? 'var(--st-failed)' : 'var(--fg3)'}
        />
      </PoKpiGrid>

      <div className="exec-drawer-section">Redução por consulta</div>
      {chart.length > 0 ? (
        <div className="hbars" role="img" aria-label="Redução por consulta">
          {chart.map(({ review, query, gain, metric }) => (
            <div className="hbar-row" key={`${review.id}-${query.name}`}>
              <div
                className="hbar-label"
                title={`${review.issue} · ${query.name} · ${metric === 'docs' ? 'documentos examinados' : 'latência DEV'}`}
              >
                {review.issue} · {query.name} <small className="muted">({metric === 'docs' ? 'docs' : 'latência'})</small>
              </div>
              <div className="hbar-track">
                <span style={{ width: (Math.abs(gain) / scale) * 100 + '%', background: gainColor(gain) }}></span>
              </div>
              <div className="hbar-val" style={{ color: gainColor(gain) }}>
                {percent(gain)}
              </div>
            </div>
          ))}
        </div>
      ) : (
        <div className="u-empty-cell">Nenhuma comparação antes/depois confirmada neste período.</div>
      )}
      {chart.length > 0 && <div className="panel-mini-foot">{legend}</div>}
      {measured.length > chart.length && (
        <div className="panel-mini-foot">Gráfico: primeiras {chart.length} consultas medidas. As demais estão na tabela.</div>
      )}

      <div className="table-wrap u-mt-12">
        <PoTable className="rt-table">
          <thead>
            <tr>
              <th>Data</th>
              <th>ISSUE / repositório</th>
              <th>Analisada?</th>
              <th>Situação</th>
              <th>Agente sugeriu mudanças?</th>
              <th>Sugestão</th>
              <th>Ganho por consulta</th>
              <th className="ta-r">Ações</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && (
              <tr>
                <td colSpan={8} className="u-empty-cell">
                  Nenhuma atividade Backend registrada para revisão neste período.
                </td>
              </tr>
            )}
            {rows.map((review) => {
              const st = statusOf(review.status)
              const waiting = !review.specialistInvoked && review.status === 'completed'
              return (
                <tr key={review.id}>
                  <td className="muted">{fmtDateTime(review.createdAt)}</td>
                  <td>
                    <span className="issue-link">{review.issue}</span>
                    <small className="muted block">{review.repository}</small>
                  </td>
                  <td>
                    {analyzed(review) ? (
                      <Pill color="var(--st-done)" soft>Sim</Pill>
                    ) : (
                      <Pill color="var(--fg3)" soft>Não</Pill>
                    )}
                  </td>
                  <td>
                    <Pill color={st.color} soft>{st.label}</Pill>
                    {waiting && <small className="muted block">aguardando confirmação do especialista</small>}
                  </td>
                  <td>
                    <SuggestedCell review={review} />
                  </td>
                  <td>
                    {review.hasSuggestion === true ? (
                      <PoButton
                        type="button"
                        className="btn-link"
                        onClick={() => setSuggestion(review)}
                        aria-label={`Ver sugestão de ${review.issue}`}
                      >
                        Ver sugestão
                      </PoButton>
                    ) : (
                      <span className="muted">—</span>
                    )}
                  </td>
                  <td>
                    <GainCell review={review} />
                  </td>
                  <td className="ta-r">
                    <PoButton
                      type="button"
                      className="btn-mini ghost"
                      onClick={() => onDetail(review.id)}
                      aria-label={`Visualizar ${review.issue}`}
                    >
                      <i className="fa-solid fa-eye"></i> Visualizar
                    </PoButton>
                  </td>
                </tr>
              )
            })}
          </tbody>
        </PoTable>
      </div>

      {data.items.length > 0 && (
        <div className="crud-pager">
          <span className="muted">
            Mostrando {rows.length} de {data.items.length}
          </span>
          <div className="pager-ctrls">
            <PoButton disabled={current <= 1} onClick={() => setPage(current - 1)} aria-label="Página anterior">
              <i className="fa-solid fa-chevron-left"></i>
            </PoButton>
            {pages.map((n) => (
              <PoButton key={n} className={n === current ? 'active' : ''} onClick={() => setPage(n)}>
                {n}
              </PoButton>
            ))}
            <PoButton disabled={current >= totalPages} onClick={() => setPage(current + 1)} aria-label="Próxima página">
              <i className="fa-solid fa-chevron-right"></i>
            </PoButton>
          </div>
        </div>
      )}

      <div className="panel-mini-foot">
        Valores negativos indicam regressão. Documentos examinados vêm do explain (estável); latência é a mediana em
        DEV. Medições em DEV não comprovam ganho em produção.
        {data.truncated && <b role="status"> Resultado limitado: reduza o período para ver o conjunto completo.</b>}
      </div>
      {suggestion && <MongoSuggestionDrawer review={suggestion} onClose={() => setSuggestion(null)} />}
    </>
  )
}

/** Detalhe da revisao, no mesmo padrao do "Detalhe da atividade" do painel. */
function MongoReviewDrawer({ id, onClose }: { id: string; onClose: () => void }) {
  const detail = useMongoReviewDetail(id)
  const d = detail.data
  return (
    <Modal title="Revisão e eficiência MongoDB" icon="fa-database" width="w-900" onClose={onClose} closeOnScrim>
      {detail.isLoading && (
        <div className="u-empty-cell">
          <i className="fa-solid fa-circle-notch fa-spin"></i> Carregando evidências…
        </div>
      )}
      {detail.isError && <div className="u-empty-cell" role="alert">Não foi possível carregar a revisão.</div>}
      {d && (
        <>
          <div className="modal-grid">
            <div>
              <small>ISSUE</small>
              <b>{d.review.issue}</b>
            </div>
            <div>
              <small>Repositório</small>
              <b>{d.review.repository}</b>
            </div>
            <div>
              <small>Situação</small>
              <Pill color={statusOf(d.review.status).color} soft>{statusOf(d.review.status).label}</Pill>
            </div>
            <div>
              <small>Registrada em</small>
              <b>{fmtDateTime(d.review.createdAt)}</b>
            </div>
          </div>

          <div className="exec-drawer-section">Parecer</div>
          <p>{d.review.summary ?? 'Revisão ainda pendente.'}</p>
          {d.review.recommendation && <p className="muted">{d.review.recommendation}</p>}

          <div className="exec-drawer-section">Consultas</div>
          {(d.review.queries ?? []).length === 0 ? (
            <div className="u-empty-cell">Nenhuma consulta registrada.</div>
          ) : (
            <div className="table-wrap">
              <PoTable className="rt-table">
                <thead>
                  <tr>
                    <th>Consulta</th>
                    <th>Recomendação / situação</th>
                    <th className="ta-r">Antes</th>
                    <th className="ta-r">Depois</th>
                    <th className="ta-r">Ganho</th>
                    <th className="ta-r">Docs examinados</th>
                    <th className="ta-r">Keys examinadas</th>
                    <th>Estágio</th>
                  </tr>
                </thead>
                <tbody>
                  {(d.review.queries ?? []).map((q) => (
                    <tr key={q.name}>
                      <td>
                        <span className="mono">{q.name}</span>
                        <small className="muted block">{q.collection}</small>
                        {(q.problem || q.summary) && <small className="muted block">{q.problem || q.summary}</small>}
                      </td>
                      <td>
                        {q.recommendation}
                        {q.rationale && <small className="muted block">{q.rationale}</small>}
                        <small className="muted block">{q.changeStatus}</small>
                      </td>
                      <td className="ta-r mono">{q.comparison ? milliseconds(q.comparison.beforeMs) : '—'}</td>
                      <td className="ta-r mono">{q.comparison ? milliseconds(q.comparison.afterMs) : '—'}</td>
                      <td className="ta-r mono" title={q.comparison?.reason}>
                        {q.comparison?.gainPercent != null ? (
                          <b style={{ color: gainColor(q.comparison.gainPercent) }}>{percent(q.comparison.gainPercent)}</b>
                        ) : (
                          <span className="muted">{q.comparison ? 'Não confirmado' : 'Sem medição'}</span>
                        )}
                      </td>
                      <td className="ta-r mono" title={q.comparison?.work?.reason}>
                        {q.comparison?.work
                          ? `${count(q.comparison.work.docsBefore)} → ${count(q.comparison.work.docsAfter)}`
                          : '—'}
                        {q.comparison?.work?.comparable && q.comparison.work.docsReductionPercent != null && (
                          <small className="block" style={{ color: gainColor(q.comparison.work.docsReductionPercent) }}>
                            {percent(q.comparison.work.docsReductionPercent)}
                          </small>
                        )}
                      </td>
                      <td className="ta-r mono">
                        {q.comparison?.work
                          ? `${count(q.comparison.work.keysBefore)} → ${count(q.comparison.work.keysAfter)}`
                          : '—'}
                      </td>
                      <td>
                        <StageChange before={q.comparison?.work?.stageBefore} after={q.comparison?.work?.stageAfter} />
                        {q.comparison?.work && !q.comparison.work.comparable && (
                          <small className="muted block">{q.comparison.work.reason}</small>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </PoTable>
            </div>
          )}
          {(d.review.queries ?? []).some((q) => q.queryShape) && (
            <details className="u-mt-12">
              <summary>Formato das consultas</summary>
              {(d.review.queries ?? []).map((q) => (
                <pre key={q.name} className="mono u-fs-12" style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
                  {q.name}: {q.queryShape}
                </pre>
              ))}
            </details>
          )}

          <div className="exec-drawer-section u-mt-12">Capturas de leitura controlada</div>
          {d.captures.length === 0 ? (
            <div className="u-empty-cell">Nenhuma captura registrada.</div>
          ) : (
            <div className="table-wrap">
              <PoTable className="rt-table">
                <thead>
                  <tr>
                    <th>Consulta</th>
                    <th>Ambiente / cenário</th>
                    <th>Capturada em</th>
                    <th className="ta-r">Amostras</th>
                    <th className="ta-r">Mediana</th>
                    <th className="ta-r">Resultados</th>
                    <th className="ta-r">Docs examinados</th>
                    <th className="ta-r">Keys examinadas</th>
                    <th>Estágio</th>
                    <th>Conjunto</th>
                  </tr>
                </thead>
                <tbody>
                  {d.captures.map((c) => (
                    <tr key={c.id}>
                      <td>
                        <span className="mono">{c.queryName}</span>
                        <small className="muted block">{c.collection}</small>
                      </td>
                      <td>
                        {c.environment.toUpperCase()}
                        <small className="muted block">{c.scenario}</small>
                      </td>
                      <td className="muted">{fmtDateTime(c.capturedAt)}</td>
                      <td className="ta-r mono" title={c.samplesMs.map((v) => milliseconds(v)).join(' · ')}>
                        {c.samplesMs.length}
                      </td>
                      <td className="ta-r mono">{milliseconds(c.medianMs)}</td>
                      <td className="ta-r mono">{c.returnedCount}</td>
                      <td className="ta-r mono">{count(c.work?.docsExamined)}</td>
                      <td className="ta-r mono">{count(c.work?.keysExamined)}</td>
                      <td>
                        <StagePill stage={c.work?.stage} />
                        {c.work?.indexName && <small className="muted block mono">{c.work.indexName}</small>}
                      </td>
                      <td>
                        <Pill color={c.stable ? 'var(--st-done)' : 'var(--st-retry)'} soft>
                          {c.stable ? 'estável' : 'instável'}
                        </Pill>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </PoTable>
            </div>
          )}

          <div className="exec-drawer-section u-mt-12">Histórico da revisão ({d.history.length})</div>
          {d.history.length === 0 ? (
            <div className="u-empty-cell">Sem histórico.</div>
          ) : (
            <div className="table-wrap">
              <PoTable className="rt-table">
                <tbody>
                  {d.history.map((r) => (
                    <tr key={r.id}>
                      <td className="muted">{fmtDateTime(r.createdAt)}</td>
                      <td>
                        <Pill color={statusOf(r.status).color} soft>{statusOf(r.status).label}</Pill>
                      </td>
                      <td>{r.summary ?? 'Pendente'}</td>
                    </tr>
                  ))}
                </tbody>
              </PoTable>
            </div>
          )}
        </>
      )}
    </Modal>
  )
}

export function MongoEfficiencyPanel({ range }: { range?: { from?: string; to?: string } }) {
  const query = useMongoEfficiency(range)
  const [detailId, setDetailId] = useState<string | null>(null)
  const sub = query.data ? `· ${query.data.analyzed} de ${query.data.total} entregas analisadas` : undefined
  return (
    <Panel title="Eficiência MongoDB" sub={sub} tools>
      {query.isLoading && (
        <div className="u-empty-cell">
          <i className="fa-solid fa-circle-notch fa-spin"></i> Carregando revisões MongoDB…
        </div>
      )}
      {query.isError && <div className="u-empty-cell" role="alert">Não foi possível carregar as métricas MongoDB.</div>}
      {query.data && <MongoEfficiencyContent data={query.data} onDetail={setDetailId} />}
      {detailId && <MongoReviewDrawer id={detailId} onClose={() => setDetailId(null)} />}
    </Panel>
  )
}
