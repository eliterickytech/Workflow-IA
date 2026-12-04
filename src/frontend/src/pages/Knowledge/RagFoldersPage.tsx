import { PoBreadcrumb, PoButtonGroup, PoButton, PoInput } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { laneColor, useFolderSources, useKnowledgeHealth } from '../../hooks/useKnowledgeAdmin'
import type { SourceCoverageDto } from '../../types/api'
import '../../styles/knowledge.css'

const fmtDate = (iso: string) =>
  new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit', year: 'numeric' })

const fmtN = (n: number) => n.toLocaleString('pt-BR')

/** Mesma normalização que a Saúde do Índice usa para nomear a fonte. */
const normPath = (p: string) => p.replace(/\\/g, '/').replace(/\/+$/, '')

const ALL = 'Todas'
const ATTENTION_PCT = 50

const pctColor = (pct: number) =>
  pct >= 90 ? 'var(--st-done)' : pct > 0 ? 'var(--st-retry)' : 'var(--st-failed)'

/**
 * Pastas Indexadas — fontes de documentos do RAG (rag_folder_sources): quais
 * pastas do repo alimentam o índice, com categoria, extensões e recursividade.
 * A cobertura (indexados / elegíveis) vem da Saúde do Índice, casada pelo caminho.
 */
export function RagFoldersPage() {
  const nav = useNavigate()
  const { data, isLoading, isError, isFetching } = useFolderSources()
  const { data: health, isLoading: healthLoading } = useKnowledgeHealth()
  const [group, setGroup] = useState(ALL)
  const [search, setSearch] = useState('')

  const coverage = useMemo(() => {
    const map = new Map<string, SourceCoverageDto>()
    ;(health?.sourceCoverage ?? []).forEach((s) => map.set(normPath(s.name), s))
    return map
  }, [health])

  const folders = useMemo(() => data ?? [], [data])
  const categories = useMemo(() => [...new Set(folders.map((f) => f.category))].sort((a, b) => a.localeCompare(b)), [folders])
  const activeGroup = group === ALL || categories.includes(group) ? group : ALL

  const rows = useMemo(() => {
    const q = search.trim().toLowerCase()
    return folders.filter((f) =>
      (activeGroup === ALL || f.category === activeGroup)
      && (!q || f.path.toLowerCase().includes(q) || (f.description ?? '').toLowerCase().includes(q)))
  }, [folders, activeGroup, search])

  const kpis = useMemo(() => {
    const scoped = folders.filter((f) => activeGroup === ALL || f.category === activeGroup)
    const cov = scoped.map((f) => coverage.get(normPath(f.path))).filter((c): c is SourceCoverageDto => !!c)
    const indexed = cov.reduce((s, c) => s + c.indexedFiles, 0)
    const eligible = cov.reduce((s, c) => s + c.eligibleFiles, 0)
    return {
      folders: scoped.length,
      recursive: scoped.filter((f) => f.recursive).length,
      indexed,
      eligible,
      pct: eligible > 0 ? Math.round((1000 * Math.min(indexed, eligible)) / eligible) / 10 : null,
      attention: cov.filter((c) => c.pct < ATTENTION_PCT).length,
    }
  }, [folders, activeGroup, coverage])

  const scope = activeGroup === ALL ? 'todas as categorias' : activeGroup
  const healthReady = !healthLoading && !!health

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Conhecimento</li>
          <li>Pastas Indexadas</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Pastas Indexadas</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            {categories.length > 1 && (
              <PoButtonGroup className="u-row u-gap-6 u-wrap" role="group" aria-label="Filtrar por categoria">
                {[ALL, ...categories].map((g) => (
                  <PoButton
                    key={g}
                    type="button"
                    className={`chip${activeGroup === g ? ' chip-on' : ''}`}
                    onClick={() => setGroup(g)}
                  >
                    {activeGroup === g && <i className="fa-solid fa-check"></i>} {g}
                  </PoButton>
                ))}
              </PoButtonGroup>
            )}
            {isFetching && (
              <div className="page-head-meta"><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</div>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-folder-tree" className="brand kpi-hero">
          <div className="stat-kicker">Pastas · {scope}</div>
          <div className="stat-value u-fs-40">{fmtN(kpis.folders)}</div>
          <div className="stat-delta">{fmtN(kpis.recursive)} recursiva{kpis.recursive === 1 ? '' : 's'}</div>
        </KpiCard>
        <StatCard
          kicker="Arquivos indexados"
          value={healthReady ? fmtN(kpis.indexed) : '—'}
          sub={healthReady ? `de ${fmtN(kpis.eligible)} arquivos elegíveis` : 'carregando cobertura…'}
          icon="fa-file-circle-check"
          iconColor="var(--st-done)"
        />
        <StatCard
          kicker="Cobertura"
          value={healthReady && kpis.pct != null ? `${kpis.pct.toLocaleString('pt-BR')}%` : '—'}
          sub="indexados ÷ elegíveis das pastas"
          icon="fa-database"
          iconColor="var(--tt-primary)"
        />
        <StatCard
          kicker="Precisam de atenção"
          value={healthReady ? fmtN(kpis.attention) : '—'}
          sub={`cobertura abaixo de ${ATTENTION_PCT}%`}
          icon="fa-triangle-exclamation"
          iconColor={kpis.attention > 0 ? 'var(--st-retry)' : 'var(--st-cancel)'}
        />
      </div>

      <Panel
        title="Fontes de documentos"
        sub={`· ${scope} · ${rows.length} ${rows.length === 1 ? 'pasta' : 'pastas'}`}
        actions={
          <div className="crud-filters">
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                type="text"
                aria-label="Buscar pasta"
                placeholder="Buscar pasta ou descrição…"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
              />
            </div>
          </div>
        }
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar as pastas. A API do RAG está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Pasta</th>
                  <th>Categoria</th>
                  <th>Descrição</th>
                  <th>Extensões</th>
                  <th>Recursiva</th>
                  <th>Cobertura</th>
                  <th>Criada em</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((f) => {
                  const c = coverage.get(normPath(f.path))
                  return (
                    <tr key={f.id}>
                      <td>
                        <span className="kb-path mono"><i className="fa-solid fa-folder-tree"></i>{f.path}</span>
                      </td>
                      <td>
                        <span className="kb-type" style={{ '--tc': laneColor(f.category) } as React.CSSProperties}>
                          {f.category}
                        </span>
                      </td>
                      <td className="muted">{f.description ?? '—'}</td>
                      <td>
                        <span className="mono u-fs-11">{f.extensions.length > 0 ? f.extensions.join(' ') : '—'}</span>
                      </td>
                      <td>
                        {f.recursive
                          ? <i className="fa-solid fa-circle-check u-t-done" title="Sim" aria-label="Sim"></i>
                          : <i className="fa-solid fa-circle-minus muted" title="Não" aria-label="Não"></i>}
                      </td>
                      <td title={c ? `${fmtN(c.indexedFiles)} de ${fmtN(c.eligibleFiles)} arquivos elegíveis indexados` : undefined}>
                        {c ? (
                          <div className="kb-bar-wrap">
                            <div className="kb-bar">
                              <span style={{ width: `${Math.max(2, c.pct)}%`, background: pctColor(c.pct) }} />
                            </div>
                            <small>{Math.round(c.pct)}%</small>
                          </div>
                        ) : <span className="muted">—</span>}
                      </td>
                      <td className="muted u-fs-12">{fmtDate(f.createdAt)}</td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton
                            type="button"
                            title="Ver documentos da categoria"
                            aria-label={`Ver documentos da categoria ${f.category}`}
                            onClick={() => nav(`/rag_documents?category=${encodeURIComponent(f.category)}`)}
                          >
                            <i className="fa-solid fa-file-lines"></i>
                          </PoButton>
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={8}>
                      <div className="empty-state">
                        <i className="fa-solid fa-folder-open"></i>
                        {folders.length === 0 ? 'Nenhuma pasta configurada.' : 'Nenhuma pasta encontrada com esses filtros.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Pastas do repositório que alimentam o índice do RAG. A cobertura
          compara os arquivos indexados com os elegíveis da pasta (extensões e padrões da fonte); o detalhe por fonte
          está na Saúde do Índice.
        </div>
      </Panel>
    </div>
  )
}
