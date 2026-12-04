import { PoTable } from '../../components/po/Table'
import { PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import type { ExecutionSummaryDto } from '../../types/api'
import { Panel, Pill } from '../../components/widgets/Widgets'
import { usePeriodExecutions } from '../../hooks/useDashboard'
import { ExecutionDetailDrawer } from './ExecutionDetailDrawer'
import { fmtDateTime, issueLabel } from './format'

const PAGE_SIZE = 10

/** Cor do status da execucao, nos mesmos tokens dos KPIs do painel. */
const STATUS_COLOR: Record<string, string> = {
  Running: 'var(--tt-primary)',
  Pending: 'var(--st-retry)',
  WaitingApproval: 'var(--st-retry)',
  Paused: 'var(--st-retry)',
  Completed: 'var(--st-done)',
  Failed: 'var(--st-failed)',
  Rejected: 'var(--st-failed)',
  Cancelled: 'var(--fg3)',
}

/**
 * Grade "Atividades do periodo" do painel operacional: uma linha por atividade, com a ultima
 * execucao no periodo, em qualquer status, agrupada e paginada no servidor. Antes mostrava so as que estavam
 * rodando, e uma atividade concluida ou cancelada sumia do painel sem rastro.
 *
 * O link da ISSUE e "Visualizar" abrem o drawer de detalhe sem sair do painel, que mostra
 * qualquer execucao do projeto, inclusive de colegas.
 */
export function LiveExecutionsTable({
  range,
  connected,
  onOpenExec,
}: {
  range: { from?: string; to?: string }
  connected: boolean
  onOpenExec: (id: string) => void
}) {
  // A pagina vale para o periodo em que foi escolhida: trocar o filtro volta para a pagina 1.
  const rangeKey = `${range.from ?? ''}|${range.to ?? ''}`
  const [paging, setPaging] = useState({ rangeKey, page: 1 })
  const page = paging.rangeKey === rangeKey ? paging.page : 1
  const setPage = (next: number | ((p: number) => number)) =>
    setPaging({ rangeKey, page: typeof next === 'function' ? next(page) : next })
  const [selected, setSelected] = useState<ExecutionSummaryDto | null>(null)
  const { data, isFetching } = usePeriodExecutions(range, page, PAGE_SIZE)

  const rows = data?.items ?? []
  const total = data?.total ?? 0
  const totalPages = Math.max(1, data?.totalPages ?? 1)
  const first = Math.max(1, Math.min(page - 2, totalPages - 4))
  const pages = Array.from({ length: Math.min(5, totalPages) }, (_, i) => first + i)

  return (
    <Panel
      title="Atividades do período"
      sub={`· ${total} ${total === 1 ? 'issue' : 'issues'} · qualquer status`}
      actions={
        <span className="live-tag">
          <i className={`fa-solid fa-circle fa-beat ${connected ? 'u-t-done' : 'u-t-cancel'}`}></i>{' '}
          {connected ? 'tempo real' : 'reconectando…'}
        </span>
      }
    >
      <div className="table-wrap">
        <PoTable className="rt-table live-table">
          <thead>
            <tr>
              <th>ISSUE</th>
              <th>Usuário</th>
              <th>Squad</th>
              <th>Data de início</th>
              <th>Data de término</th>
              <th>Status</th>
              <th className="ta-r">Ações</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && (
              <tr>
                <td colSpan={7} className="u-empty-block">
                  {isFetching ? 'Carregando…' : 'Nenhuma atividade no período.'}
                </td>
              </tr>
            )}
            {rows.map((a) => {
              const issue = issueLabel(a)
              return (
                <tr key={a.id}>
                  <td>
                    <a className="issue-link" title={issue} onClick={() => setSelected(a)}>
                      {issue}
                    </a>
                  </td>
                  <td>{a.ownerName || '—'}</td>
                  <td className="muted">{a.ownerSquad || '—'}</td>
                  <td className="muted">{fmtDateTime(a.startedAt)}</td>
                  <td className="muted">{a.completedAt ? fmtDateTime(a.completedAt) : '—'}</td>
                  <td>
                    <Pill color={STATUS_COLOR[a.status] ?? 'var(--fg3)'} soft>
                      {a.statusName || a.status}
                    </Pill>
                  </td>
                  <td className="ta-r">
                    <PoButton
                      type="button"
                      className="btn-mini ghost"
                      onClick={() => setSelected(a)}
                      aria-label={`Visualizar ${issue}`}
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

      <div className="crud-pager">
        <span className="muted">
          Mostrando {rows.length} de {total}
        </span>
        <div className="pager-ctrls">
          <PoButton disabled={page <= 1} onClick={() => setPage((p) => p - 1)} aria-label="Página anterior">
            <i className="fa-solid fa-chevron-left"></i>
          </PoButton>
          {pages.map((n) => (
            <PoButton key={n} className={n === page ? 'active' : ''} onClick={() => setPage(n)}>
              {n}
            </PoButton>
          ))}
          <PoButton disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)} aria-label="Próxima página">
            <i className="fa-solid fa-chevron-right"></i>
          </PoButton>
        </div>
      </div>

      {selected && (
        <ExecutionDetailDrawer execution={selected} onClose={() => setSelected(null)} onOpenExec={onOpenExec} />
      )}
    </Panel>
  )
}
