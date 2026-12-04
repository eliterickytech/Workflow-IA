import { PoBreadcrumb, PoInput, PoSelect, PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Modal } from '../../components/ui/Modal'
import { Panel, StatCard } from '../../components/widgets/Widgets'
import { useCurateMemory, useExecutionMemories, useExecutionMemory } from '../../hooks/useCuratedKnowledge'
import { useAuth } from '../../lib/auth'
import { apiErrorMessage } from '../../lib/api'

export function ExecutionMemoriesPage() {
  const { data = [], isLoading, isError, refetch } = useExecutionMemories()
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('all')
  const [selected, setSelected] = useState<string | null>(null)
  const rows = data.filter(x => (status === 'all' || (status === 'discarded' ? x.discarded : status === 'approved' ? x.humanApproved && !x.discarded : !x.discarded)) &&
    `${x.issue ?? ''} ${x.activityName ?? ''} ${x.workflowName ?? ''} ${x.agents.join(' ')}`.toLocaleLowerCase('pt-BR').includes(search.toLocaleLowerCase('pt-BR')))
  return <div>
    <div className="page-head"><PoBreadcrumb className="crumb"><li>Memória</li><li>Memórias de Execução</li></PoBreadcrumb><div className="page-head-row"><h1 className="page-h1">Memórias de Execução</h1></div></div>
    <div className="kpi-row act-summary">
      <StatCard kicker="Memórias" value={data.length} brand icon="fa-lightbulb" sub="Até 500 mais recentes do projeto" />
      <StatCard kicker="Validadas" value={data.filter(x => x.humanApproved && !x.discarded).length} icon="fa-circle-check" />
      <StatCard kicker="Descartadas" value={data.filter(x => x.discarded).length} icon="fa-box-archive" />
      <StatCard kicker="Com falha" value={data.filter(x => x.hasFailure).length} icon="fa-triangle-exclamation" />
    </div>
    <Panel title="Conhecimento das execuções" sub="Resumos gerados ao finalizar as atividades">
      <div className="u-row u-gap-8"><PoInput className="form-input" aria-label="Buscar memória" placeholder="Buscar ISSUE, workflow ou agente…" value={search} onChange={e => setSearch(e.target.value)} />
        <PoSelect className="form-input" aria-label="Situação" value={status} onChange={e => setStatus(e.target.value)}><option value="all">Todas</option><option value="active">Ativas</option><option value="approved">Validadas</option><option value="discarded">Descartadas</option></PoSelect></div>
      {isError && <p role="alert">Não foi possível carregar as memórias. <PoButton className="btn-mini" onClick={() => refetch()}>Tentar novamente</PoButton></p>}
      <div className="table-wrap"><PoTable className="rt-table"><thead><tr><th>ISSUE</th><th>Workflow</th><th>Agentes</th><th>Situação</th><th>Criada em</th><th>Ações</th></tr></thead><tbody>
        {rows.map(x => <tr key={x.id}><td>{x.issue || 'Sem ISSUE'}<div className="muted">{x.activityName}</div></td><td>{x.workflowName || '—'}</td><td>{x.agents.join(', ') || '—'}</td><td>{x.discarded ? 'Descartada' : x.humanApproved ? 'Validada' : 'Aguardando curadoria'}</td><td>{new Date(x.createdAt).toLocaleString('pt-BR')}</td><td><PoButton className="btn-mini" aria-label={`Visualizar ${x.issue || x.id}`} onClick={() => setSelected(x.id)}><i className="fa-solid fa-eye" /></PoButton></td></tr>)}
        {!rows.length && <tr><td colSpan={6}>{isLoading ? 'Carregando…' : isError ? 'Dados indisponíveis.' : 'Nenhuma memória encontrada.'}</td></tr>}
      </tbody></PoTable></div>
    </Panel>
    {selected && <MemoryDetail id={selected} onClose={() => setSelected(null)} />}
  </div>
}

function MemoryDetail({ id, onClose }: { id: string; onClose: () => void }) {
  const { data, isLoading, isError } = useExecutionMemory(id)
  const curate = useCurateMemory()
  const { isAdmin, isGlobalAdmin } = useAuth()
  return <Modal title={data?.title ?? 'Memória de execução'} onClose={onClose} width="w-900">
    {isLoading && <p>Carregando…</p>}{isError && <p role="alert">Não foi possível carregar o detalhe.</p>}
    {data && <>
      <Link to={`/executions/${data.summary.executionId}`}>Ver execução de {data.summary.issue || 'origem'}</Link>
      <p>Build: {data.summary.buildSucceeded ? 'aprovado' : 'não confirmado'} · Testes: {data.summary.testsSucceeded ? 'aprovados' : 'não confirmados'} · Confiança: {Math.round(data.summary.confidence * 100)}%</p>
      <pre style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{data.content}</pre>
      <h3>Arquivos alterados</h3><ul>{data.changedFiles.map(file => <li key={file}><code>{file}</code></li>)}</ul>
      {data.failureReason && <p>Falha: {data.failureReason}</p>}{data.approvalFeedback && <p>Validação: {data.approvalFeedback}</p>}
      {(isAdmin || isGlobalAdmin) && <div className="u-row u-gap-8">
        {!data.summary.discarded && <PoButton className="btn-mini primary" disabled={curate.isPending || data.summary.humanApproved} onClick={() => curate.mutate({ id, action: 'approve' })}>Validar memória</PoButton>}
        <PoButton className="btn-mini" disabled={curate.isPending} onClick={() => curate.mutate({ id, action: data.summary.discarded ? 'restore' : 'discard' })}>{data.summary.discarded ? 'Restaurar' : 'Descartar'}</PoButton>
      </div>}
      {curate.isError && <p role="alert">{apiErrorMessage(curate.error)}</p>}
    </>}
  </Modal>
}
