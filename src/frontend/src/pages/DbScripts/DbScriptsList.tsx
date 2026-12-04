import { PoBreadcrumb, PoButton, PoInput, PoSelect } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// DbScriptsList — tabela dos scripts de banco do projeto ativo, no padrao da lista de Agentes.
// Inativo = importado do hr-peoplebudget-workflow e ainda nao convertido em passos.
import { useMemo, useState } from 'react'
import { Panel, Pill } from '../../components/widgets/Widgets'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { apiErrorMessage } from '../../lib/api'
import { useDbScripts, useDeactivateDbScript } from '../../hooks/useDbScripts'
import type { DbScriptDto } from '../../types/api'
import { relativeTime } from '../Agents/agentDisplay'
import { scriptVisual } from './dbScriptDisplay'

const PAGE_SIZE = 10

type StatusFilter = 'all' | 'active' | 'inactive'

export function DbScriptsList({
  onEdit,
  onRun,
  onNew,
}: {
  onEdit: (s: DbScriptDto) => void
  onRun: (s: DbScriptDto) => void
  onNew: () => void
}) {
  const { data: scripts, isFetching } = useDbScripts()
  const deactivate = useDeactivateDbScript()
  const confirm = useConfirm()
  const toast = useToast()

  const [q, setQ] = useState('')
  const [category, setCategory] = useState('')
  const [status, setStatus] = useState<StatusFilter>('all')
  const [page, setPage] = useState(1)

  const all = useMemo(() => scripts ?? [], [scripts])
  const categories = useMemo(
    () => Array.from(new Set(all.map((s) => s.category).filter(Boolean))).sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [all],
  )
  const filtered = useMemo(() => {
    const ql = q.trim().toLowerCase()
    return all.filter((s) =>
      (!ql || [s.key, s.name, s.description].some((f) => (f ?? '').toLowerCase().includes(ql)))
      && (!category || s.category === category)
      && (status === 'all' || (status === 'active') === s.isActive))
  }, [all, q, category, status])

  const activeCount = all.filter((s) => s.isActive).length
  const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE))
  const pageSafe = Math.min(page, totalPages)
  const rows = filtered.slice((pageSafe - 1) * PAGE_SIZE, pageSafe * PAGE_SIZE)

  const onFilterChange = (fn: () => void) => { fn(); setPage(1) }

  const handleDeactivate = async (s: DbScriptDto) => {
    const ok = await confirm({
      title: 'Desativar script?',
      message: <>O script <b>{s.name}</b> deixa de aparecer para execução. O histórico de versões e de execuções é mantido.</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    deactivate.mutate(s.id, {
      onSuccess: () => toast.success('Script desativado', `"${s.name}" não aparece mais para execução.`),
      onError: (e) => toast.error('Falha ao desativar', apiErrorMessage(e)),
    })
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Orquestração</li>
          <li>Scripts de Banco</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Scripts de Banco</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{all.length} registro{all.length !== 1 ? 's' : ''} · {activeCount} ativo{activeCount !== 1 ? 's' : ''}</>}
            </div>
            <PoButton className="btn-mini brand" onClick={onNew}>
              <i className="fa-solid fa-plus"></i> Novo script
            </PoButton>
          </div>
        </div>
      </div>

      <Panel
        title="Scripts de banco"
        sub={`· ${filtered.length} registros`}
        actions={
          <div className="crud-filters">
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                value={q}
                onChange={(e) => onFilterChange(() => setQ(e.target.value))}
                placeholder="Buscar por nome ou chave…"
              />
            </div>
            <PoSelect
              className="crud-select"
              value={category}
              aria-label="Filtrar por categoria"
              onChange={(e) => onFilterChange(() => setCategory(e.target.value))}
            >
              <option value="">Todas as categorias</option>
              {categories.map((c) => <option key={c} value={c}>{c}</option>)}
            </PoSelect>
            <PoSelect
              className="crud-select"
              value={status}
              aria-label="Filtrar por situação"
              onChange={(e) => onFilterChange(() => setStatus(e.target.value as StatusFilter))}
            >
              <option value="all">Todas as situações</option>
              <option value="active">Ativos</option>
              <option value="inactive">Aguardando conversão</option>
            </PoSelect>
          </div>
        }
      >
        <div className="table-wrap">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Script</th>
                <th>Categoria</th>
                <th>Competências</th>
                <th>Ambientes</th>
                <th>Situação</th>
                <th>Versão</th>
                <th>Atualizado</th>
                <th className="ta-r">Ações</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((s) => {
                const { icon, color } = scriptVisual(s)
                return (
                  <tr key={s.id}>
                    <td>
                      <div className="crud-agent u-pointer" onClick={() => onEdit(s)}>
                        <span className="crud-av" style={{ background: color }}><i className={`fa-solid ${icon}`}></i></span>
                        <div>
                          <b>{s.name}</b>
                          <small className="agent-id">{s.key}</small>
                        </div>
                      </div>
                    </td>
                    <td><span className="ver-chip">{s.category || '—'}</span></td>
                    <td>
                      <div className="skill-chips">
                        {s.isActive
                          ? s.capabilities.map((c) => <Pill key={c} color={color}>{c}</Pill>)
                          : <small className="muted">—</small>}
                      </div>
                    </td>
                    <td>
                      <div className="skill-chips">
                        {s.environments.map((e) => <Pill key={e} color={color} soft>{e.toUpperCase()}</Pill>)}
                      </div>
                    </td>
                    <td>
                      <span className={`dot-status ${s.isActive ? 'on' : 'off'}`}>
                        {s.isActive ? 'Ativo' : 'Aguardando conversão'}
                      </span>
                    </td>
                    <td><span className="ver-chip">v{s.version}</span></td>
                    <td className="muted">{relativeTime(s.updatedAt)}</td>
                    <td className="ta-r">
                      <PoActions className="row-actions">
                        <PoButton title={s.isActive ? 'Executar' : 'Converta e ative para executar'} onClick={() => onRun(s)} disabled={!s.isActive}>
                          <i className="fa-solid fa-play"></i>
                        </PoButton>
                        <PoButton title="Editar" onClick={() => onEdit(s)}>
                          <i className="fa-solid fa-pen"></i>
                        </PoButton>
                        <PoButton title="Desativar" className="danger" onClick={() => void handleDeactivate(s)} disabled={!s.isActive}>
                          <i className="fa-solid fa-trash"></i>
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
                      <i className="fa-solid fa-database"></i>
                      {isFetching ? 'Carregando…' : 'Nenhum script encontrado.'}
                    </div>
                  </td>
                </tr>
              )}
            </tbody>
          </PoTable>
        </div>

        <div className="crud-pager">
          <span className="muted">
            Mostrando {rows.length} de {filtered.length}
          </span>
          <div className="pager-ctrls">
            <PoButton disabled={pageSafe <= 1} onClick={() => setPage((p) => p - 1)}>
              <i className="fa-solid fa-chevron-left"></i>
            </PoButton>
            {Array.from({ length: totalPages }, (_, i) => i + 1).map((n) => (
              <PoButton key={n} className={n === pageSafe ? 'active' : ''} onClick={() => setPage(n)}>
                {n}
              </PoButton>
            ))}
            <PoButton disabled={pageSafe >= totalPages} onClick={() => setPage((p) => p + 1)}>
              <i className="fa-solid fa-chevron-right"></i>
            </PoButton>
          </div>
        </div>
      </Panel>
    </div>
  )
}
