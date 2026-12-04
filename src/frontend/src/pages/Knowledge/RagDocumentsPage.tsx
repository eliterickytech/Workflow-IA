import { PoBreadcrumb, PoSelect, PoInput, PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Modal } from '../../components/ui/Modal'
import { laneColor, useRagDocument, useRagDocuments } from '../../hooks/useKnowledgeAdmin'
import '../../styles/knowledge.css'

const PAGE_SIZE = 25

const fmtDate = (iso: string) =>
  new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' })

const fmtN = (n: number) => n.toLocaleString('pt-BR')

const plural = (n: number, one: string, many: string) => `${fmtN(n)} ${n === 1 ? one : many}`

/** Detalhe de um arquivo: metadados e os chunks na ordem, no painel lateral padrão. */
function DocumentDetailModal({ source, onClose }: { source: string; onClose: () => void }) {
  const { data: detail, isLoading, isError } = useRagDocument(source)
  return (
    <Modal title={source} icon="fa-file-lines" width="w-900" onClose={onClose} closeOnScrim>
      {isLoading && <div className="u-empty-cell">Carregando…</div>}
      {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar o documento.</div>}
      {detail && (
        <>
          <div className="kb-doc-stats">
            <span>
              <small>Categoria</small>
              <b><span className="kb-type" style={{ '--tc': laneColor(detail.category) } as React.CSSProperties}>{detail.category}</span></b>
            </span>
            <span><small>Módulo</small><b>{detail.module ?? '—'}</b></span>
            <span><small>Tópico</small><b>{detail.topic ?? '—'}</b></span>
            <span><small>Chunks</small><b>{detail.chunks.length}</b></span>
            <span><small>Indexado em</small><b>{fmtDate(detail.lastIndexedAt)}</b></span>
          </div>
          {detail.chunks.map((c) => (
            <div key={c.index}>
              <div className="kb-chunk-path">
                <i className="fa-solid fa-puzzle-piece"></i>
                chunk {c.index + 1} de {detail.chunks.length} · {fmtN(c.content.length)} caracteres
              </div>
              <pre className="kb-code" style={{ whiteSpace: 'pre-wrap' }}>{c.content}</pre>
            </div>
          ))}
        </>
      )}
    </Modal>
  )
}

/**
 * Documentos RAG — catálogo dos ARQUIVOS indexados. A collection guarda 1 doc
 * por CHUNK (pedaço do arquivo para embedding); aqui os chunks são agrupados
 * por source: 1 linha = 1 arquivo, com nº de chunks e tamanho total. Filtro de
 * categoria (combo, sincronizado com ?category=) e busca são aplicados no
 * servidor, junto com a paginação. O detalhe abre no painel lateral.
 */
export function RagDocumentsPage() {
  const [params, setParams] = useSearchParams()
  const category = params.get('category')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [selSource, setSelSource] = useState<string | null>(null)

  const { data, isLoading, isError, isFetching } = useRagDocuments(category, search, page, PAGE_SIZE)

  const total = data?.total ?? 0
  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE))

  const categories = useMemo(() => {
    const list = data?.categories ?? []
    // Categoria vinda da URL (ex.: link da Saúde do Índice) sem arquivo no escopo continua selecionável.
    return category && !list.some((c) => c.category === category) ? [...list, { category, count: 0 }] : list
  }, [data, category])

  const kpis = useMemo(() => {
    const list = data?.categories ?? []
    return {
      files: list.reduce((s, c) => s + c.count, 0),
      categories: list.length,
      top: list.reduce<(typeof list)[number] | null>((best, c) => (!best || c.count > best.count ? c : best), null),
    }
  }, [data])

  const setCategory = (c: string | null) => {
    setPage(1)
    setSelSource(null)
    setParams(c ? { category: c } : {})
  }

  const filtered = !!category || !!search.trim()

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Conhecimento</li>
          <li>Documentos RAG</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Documentos RAG</h1>
          <div className="u-ml-auto page-head-meta">
            {isFetching
              ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
              : <>{plural(total, 'arquivo', 'arquivos')}</>}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-file-shield" className="brand kpi-hero">
          <div className="stat-kicker">Arquivos indexados</div>
          <div className="stat-value u-fs-40">{fmtN(kpis.files)}</div>
          <div className="stat-delta">no escopo do projeto ativo</div>
        </KpiCard>
        <StatCard
          kicker="Categorias"
          value={fmtN(kpis.categories)}
          sub="categorias distintas no índice"
          icon="fa-tags"
          iconColor="var(--wf-middle)"
        />
        <StatCard
          kicker="Maior categoria"
          value={kpis.top ? fmtN(kpis.top.count) : '—'}
          sub={kpis.top ? kpis.top.category : 'sem documentos indexados'}
          icon="fa-ranking-star"
          iconColor="var(--tt-primary)"
        />
        <StatCard
          kicker="No filtro atual"
          value={fmtN(total)}
          sub={filtered ? 'arquivos que atendem aos filtros' : 'sem filtro aplicado'}
          icon="fa-filter"
          iconColor={filtered ? 'var(--st-retry)' : 'var(--st-cancel)'}
        />
      </div>

      <Panel
        title="Arquivos indexados"
        sub={`· ${category ?? 'todas as categorias'} · ${plural(total, 'arquivo', 'arquivos')}`}
        actions={
          <div className="crud-filters">
            <PoSelect
              className="crud-select"
              aria-label="Filtrar por categoria"
              value={category ?? ''}
              onChange={(e) => setCategory(e.target.value || null)}
            >
              <option value="">Todas as categorias ({fmtN(kpis.files)})</option>
              {categories.map((c) => (
                <option key={c.category} value={c.category}>{c.category} ({fmtN(c.count)})</option>
              ))}
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                type="text"
                aria-label="Buscar por arquivo"
                placeholder="Buscar por arquivo…"
                value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1) }}
              />
            </div>
          </div>
        }
      >
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar os documentos. A API do RAG está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Arquivo (source)</th>
                  <th>Categoria</th>
                  <th>Módulo</th>
                  <th>Tópico</th>
                  <th className="ta-r">Chunks</th>
                  <th className="ta-r">Tamanho</th>
                  <th>Indexado em</th>
                </tr>
              </thead>
              <tbody>
                {data?.items.map((d) => (
                  <tr key={d.source} className="u-pointer" title="Ver chunks do arquivo" onClick={() => setSelSource(d.source)}>
                    <td>
                      <span className="kb-path"><i className="fa-solid fa-file-lines"></i>{d.source}</span>
                    </td>
                    <td>
                      <span className="kb-type" style={{ '--tc': laneColor(d.category) } as React.CSSProperties}>
                        {d.category}
                      </span>
                    </td>
                    <td className="muted">{d.module ?? '—'}</td>
                    <td className="muted">{d.topic ?? '—'}</td>
                    <td className="ta-r mono">{d.chunks}</td>
                    <td className="ta-r mono">{fmtN(d.totalLength)}</td>
                    <td className="muted u-fs-12">{fmtDate(d.lastIndexedAt)}</td>
                  </tr>
                ))}
                {data && data.items.length === 0 && (
                  <tr>
                    <td colSpan={7}>
                      <div className="empty-state">
                        <i className="fa-solid fa-file-circle-question"></i>
                        {filtered ? 'Nenhum arquivo encontrado com esses filtros.' : 'Nenhum arquivo indexado.'}
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        )}

        {totalPages > 1 && (
          <div className="crud-pager">
            <span className="muted u-fs-12">Página {fmtN(page)} de {fmtN(totalPages)} · {plural(total, 'arquivo', 'arquivos')}</span>
            <div className="pager-ctrls u-row u-gap-6">
              <PoButton className="btn-mini ghost xs" disabled={page <= 1} onClick={() => setPage((p) => Math.max(1, p - 1))}>
                <i className="fa-solid fa-chevron-left"></i> Anterior
              </PoButton>
              <PoButton className="btn-mini ghost xs" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                Próximo <i className="fa-solid fa-chevron-right"></i>
              </PoButton>
            </div>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Cada linha é um arquivo; o índice guarda o arquivo em chunks
          (pedaços para o embedding). Categoria e busca filtram no servidor. Clique numa linha para ver os chunks.
        </div>
      </Panel>

      {selSource && <DocumentDetailModal source={selSource} onClose={() => setSelSource(null)} />}
    </div>
  )
}
