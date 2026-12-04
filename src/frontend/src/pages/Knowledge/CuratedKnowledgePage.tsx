import { PoBreadcrumb, PoButton, PoInput, PoSelect, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Modal } from '../../components/ui/Modal'
import { Panel, StatCard } from '../../components/widgets/Widgets'
import { useKnowledgeItems, useSaveKnowledge } from '../../hooks/useCuratedKnowledge'
import type { KnowledgeItem, KnowledgeKind } from '../../hooks/useCuratedKnowledge'
import { useAuth } from '../../lib/auth'
import { apiErrorMessage } from '../../lib/api'

export function CuratedKnowledgePage({ kind }: { kind: KnowledgeKind }) {
  const { data = [], isLoading, isError, refetch } = useKnowledgeItems(kind)
  const { isAdmin, isGlobalAdmin } = useAuth()
  const canWrite = isAdmin || isGlobalAdmin
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('active')
  const [selected, setSelected] = useState<KnowledgeItem | null>(null)
  const [editing, setEditing] = useState<KnowledgeItem | null | undefined>()
  const title = kind === 'playbooks' ? 'Playbooks' : 'Padrões de Solução'
  const rows = data.filter(item => (status === 'all' || item.isActive === (status === 'active')) &&
    `${item.title} ${item.sourceIssue ?? ''} ${item.tags.join(' ')}`.toLocaleLowerCase('pt-BR').includes(search.toLocaleLowerCase('pt-BR')))

  return <div>
    <div className="page-head">
      <PoBreadcrumb className="crumb"><li>Memória</li><li>{title}</li></PoBreadcrumb>
      <div className="page-head-row"><h1 className="page-h1">{title}</h1>
        {canWrite && <PoButton className="btn-mini primary u-ml-auto" onClick={() => setEditing(null)}><i className="fa-solid fa-plus" /> Novo cadastro</PoButton>}
      </div>
    </div>
    <div className="kpi-row act-summary">
      <StatCard kicker="Cadastros" value={data.length} brand icon="fa-book" sub="Projeto ativo" />
      <StatCard kicker="Ativos" value={data.filter(x => x.isActive).length} icon="fa-circle-check" />
      <StatCard kicker="Arquivados" value={data.filter(x => !x.isActive).length} icon="fa-box-archive" />
      <StatCard kicker="Com ISSUE de origem" value={data.filter(x => x.sourceIssue).length} icon="fa-link" />
    </div>
    <Panel title={title} sub="Conhecimento curado do projeto">
      <div className="u-row u-gap-8 u-items-center">
        <PoInput className="form-input" aria-label="Buscar conhecimento" placeholder="Buscar título, ISSUE ou etiqueta…" value={search} onChange={e => setSearch(e.target.value)} />
        <PoSelect className="form-input" aria-label="Situação" value={status} onChange={e => setStatus(e.target.value)}>
          <option value="active">Ativos</option><option value="archived">Arquivados</option><option value="all">Todos</option>
        </PoSelect>
      </div>
      {isError && <p role="alert">Não foi possível carregar os cadastros. <PoButton className="btn-mini" onClick={() => refetch()}>Tentar novamente</PoButton></p>}
      <div className="table-wrap"><PoTable className="rt-table"><thead><tr><th>Título</th><th>Etiquetas</th><th>ISSUE de origem</th><th>Situação</th><th>Ações</th></tr></thead>
        <tbody>{rows.map(item => <tr key={item.id}><td>{item.title}</td><td>{item.tags.join(', ') || '—'}</td><td>{item.sourceIssue || '—'}</td><td>{item.isActive ? 'Ativo' : 'Arquivado'}</td>
          <td><PoActions className="row-actions"><PoButton aria-label={`Visualizar ${item.title}`} onClick={() => setSelected(item)}><i className="fa-solid fa-eye" /></PoButton>
            {canWrite && <PoButton aria-label={`Editar ${item.title}`} onClick={() => setEditing(item)}><i className="fa-solid fa-pen" /></PoButton>}</PoActions></td></tr>)}
          {!rows.length && <tr><td colSpan={5}>{isLoading ? 'Carregando…' : isError ? 'Dados indisponíveis.' : 'Nenhum cadastro encontrado.'}</td></tr>}
        </tbody></PoTable></div>
    </Panel>
    {selected && <Modal title={selected.title} onClose={() => setSelected(null)}>
      {kind === 'playbooks' ? <><h3>Objetivo</h3><p>{selected.objective || '—'}</p><h3>Quando utilizar</h3><p>{selected.trigger || '—'}</p><h3>Passos</h3><ol>{selected.steps?.map((step, i) => <li key={i}>{step}</li>)}</ol></>
        : <><h3>Problema</h3><p className="u-pre-wrap">{selected.problem}</p><h3>Solução</h3><p className="u-pre-wrap">{selected.solution}</p><h3>Aplicabilidade</h3><p>{selected.applicability || '—'}</p></>}
      <p>ISSUE de origem: {selected.sourceIssue || 'Não informada'}</p>
      {selected.sourceExecutionId && <Link to={`/executions/${selected.sourceExecutionId}`}>Ver execução de origem</Link>}
    </Modal>}
    {editing !== undefined && <KnowledgeEditor key={editing?.id ?? 'new'} kind={kind} item={editing} onClose={() => setEditing(undefined)} />}
  </div>
}

function KnowledgeEditor({ kind, item, onClose }: { kind: KnowledgeKind; item: KnowledgeItem | null; onClose: () => void }) {
  const save = useSaveKnowledge(kind)
  const [title, setTitle] = useState(item?.title ?? '')
  const [first, setFirst] = useState((kind === 'playbooks' ? item?.objective : item?.problem) ?? '')
  const [second, setSecond] = useState((kind === 'playbooks' ? item?.trigger : item?.applicability) ?? '')
  const [content, setContent] = useState((kind === 'playbooks' ? item?.steps?.join('\n') : item?.solution) ?? '')
  const [tags, setTags] = useState(item?.tags.join(', ') ?? '')
  const [issue, setIssue] = useState(item?.sourceIssue ?? '')
  const [active, setActive] = useState(item?.isActive ?? true)
  return <Modal title={item ? 'Editar cadastro' : 'Novo cadastro'} onClose={onClose}>
    <form className="u-col u-gap-14" onSubmit={async e => {
      e.preventDefault()
      try {
        await save.mutateAsync({ id: item?.id, payload: { title, tags: tags.split(',').map(t => t.trim()).filter(Boolean), sourceIssue: issue, isActive: active,
          ...(kind === 'playbooks' ? { objective: first, trigger: second, steps: content.split('\n').map(t => t.trim()).filter(Boolean) }
            : { problem: first, applicability: second, solution: content }) } })
        onClose()
      } catch {
        // A mensagem da mutacao permanece no formulario.
      }
    }}>
      <label>Título<PoInput className="form-input" required value={title} onChange={e => setTitle(e.target.value)} /></label>
      <label>{kind === 'playbooks' ? 'Objetivo' : 'Problema'}<PoTextarea className="form-input" rows={3} required={kind !== 'playbooks'} value={first} onChange={e => setFirst(e.target.value)} /></label>
      <label>{kind === 'playbooks' ? 'Quando utilizar' : 'Aplicabilidade'}<PoTextarea className="form-input" rows={2} value={second} onChange={e => setSecond(e.target.value)} /></label>
      <label>{kind === 'playbooks' ? 'Passos (um por linha, na ordem de execução)' : 'Solução'}<PoTextarea className="form-input" rows={8} required value={content} onChange={e => setContent(e.target.value)} /></label>
      <label>Etiquetas (separadas por vírgula)<PoInput className="form-input" value={tags} onChange={e => setTags(e.target.value)} /></label>
      <label>ISSUE de origem<PoInput className="form-input" value={issue} onChange={e => setIssue(e.target.value)} /></label>
      {item && <label><PoCheckbox type="checkbox" checked={active} onChange={e => setActive(e.target.checked)} /> Ativo (desmarque para arquivar)</label>}
      {save.isError && <p role="alert">{apiErrorMessage(save.error)}</p>}
      <PoButton className="btn-mini primary" disabled={save.isPending || !title.trim() || !content.trim()} type="submit">{save.isPending ? 'Salvando…' : 'Salvar'}</PoButton>
    </form>
  </Modal>
}
