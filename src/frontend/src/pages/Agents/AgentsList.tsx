import { PoBreadcrumb, PoButton, PoInput } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// AgentsList — tabela de agentes especialistas, fiel ao mock do Portal Admin
// (AgentsList). Lista vem de GET /api/agents; nomes de skills de GET /api/skills;
// custo medio de /api/dashboard/metrics (avgCostAgents). "Runs 30d" ainda nao e
// exposto pelo backend -> exibe "—".
import { useMemo, useState } from 'react'
import { Panel, Pill } from '../../components/widgets/Widgets'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { useAgents, useDeactivateAgent } from '../../hooks/useAgents'
import { useProjects } from '../../hooks/useProjects'
import { useSkills } from '../../hooks/useSkills'
import { useTools } from '../../hooks/useTools'
import type { AgentDto } from '../../types/api'
import { agentDisplay, relativeTime } from './agentDisplay'

const PAGE_SIZE = 10

export function AgentsList({
  onEdit,
  onNew,
  onDuplicate,
}: {
  onEdit: (a: AgentDto) => void
  onNew: () => void
  onDuplicate: (a: AgentDto) => void
}) {
  const { data: agents, isFetching } = useAgents()
  const { data: skills } = useSkills()
  const { data: tools } = useTools()
  const { data: projects } = useProjects()
  const deactivate = useDeactivateAgent()
  const confirm = useConfirm()
  const toast = useToast()

  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)

  const skillName = useMemo(() => {
    const m = new Map<string, string>()
    skills?.forEach((s) => m.set(s.id, s.name))
    return m
  }, [skills])

  const toolName = useMemo(() => {
    const m = new Map<string, string>()
    tools?.forEach((t) => m.set(t.id, t.displayName || t.name))
    return m
  }, [tools])

  const projectName = useMemo(() => {
    const m = new Map<string, string>()
    projects?.forEach((p) => m.set(p.id, p.name))
    return m
  }, [projects])

  const all = agents ?? []
  const filtered = useMemo(() => {
    const ql = q.toLowerCase()
    return all.filter(
      (a) => a.name.toLowerCase().includes(ql) || a.displayName.toLowerCase().includes(ql),
    )
  }, [all, q])

  const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE))
  const pageSafe = Math.min(page, totalPages)
  const rows = filtered.slice((pageSafe - 1) * PAGE_SIZE, pageSafe * PAGE_SIZE)

  const onFilterChange = (fn: () => void) => { fn(); setPage(1) }

  const handleDelete = async (a: AgentDto) => {
    const ok = await confirm({
      title: 'Desativar agente?',
      message: <>O agente <b>{a.name}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    deactivate.mutate(a.id, {
      onSuccess: () => toast.success('Agente desativado', `"${a.name}" saiu do catálogo.`),
      onError: () => toast.error('Falha ao desativar', 'Tente novamente em instantes.'),
    })
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Orquestração</li>
          <li>Agentes</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Agentes</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{agents?.length ?? 0} registro{(agents?.length ?? 0) !== 1 ? 's' : ''}</>
              }
            </div>
            <PoButton className="btn-mini brand" onClick={onNew}>
              <i className="fa-solid fa-plus"></i> Novo agente
            </PoButton>
          </div>
        </div>
      </div>

      <Panel
        title="Agentes especialistas"
        sub={`· ${filtered.length} registros`}
        actions={
          <div className="crud-filters">
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                value={q}
                onChange={(e) => onFilterChange(() => setQ(e.target.value))}
                placeholder="Buscar por nome ou ID…"
              />
            </div>
          </div>
        }
      >
        <div className="table-wrap">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Agente</th>
                <th>Escopo</th>
                <th>Habilidades</th>
                <th>Ferramentas</th>
                <th>Situação</th>
                <th>Atualizado</th>
                <th className="ta-r">Ações</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((a) => {
                const { short, color } = agentDisplay(a.name)
                const skillNames = a.skills.map((s) => skillName.get(s.skillId) ?? '…')
                const agentTools = a.tools ?? []
                return (
                  <tr key={a.id}>
                    <td>
                      <div className="crud-agent">
                        <span className="crud-av" style={{ background: color }}>{short}</span>
                        <div>
                          <b>{a.name}</b>
                          <small className="agent-id">{a.displayName}</small>
                        </div>
                      </div>
                    </td>
                    <td>
                      <span
                        className="ver-chip"
                        title={a.projectId == null ? 'Agente do catálogo compartilhado' : 'Agente do projeto'}
                      >
                        {a.projectId == null ? 'Compartilhado' : projectName.get(a.projectId) ?? 'Projeto'}
                      </span>
                    </td>
                    <td>
                      <div className="skill-chips">
                        {skillNames.slice(0, 2).map((s, j) => (
                          <Pill key={j} color={color}>{s}</Pill>
                        ))}
                        {skillNames.length > 2 && <Pill color={color}>+{skillNames.length - 2}</Pill>}
                        {skillNames.length === 0 && <small className="muted">—</small>}
                      </div>
                    </td>
                    <td>
                      <div className="skill-chips">
                        {agentTools.slice(0, 2).map((t) => (
                          <Pill key={t.id} color={color}>{toolName.get(t.toolId) ?? '…'}</Pill>
                        ))}
                        {agentTools.length > 2 && <Pill color={color}>+{agentTools.length - 2}</Pill>}
                        {agentTools.length === 0 && <small className="muted">—</small>}
                      </div>
                    </td>
                    <td>
                      <span className={`dot-status ${a.isActive ? 'on' : 'off'}`}>
                        {a.isActive ? 'Ativo' : 'Inativo'}
                      </span>
                    </td>
                    <td className="muted">{relativeTime(a.createdAt)}</td>
                    <td className="ta-r">
                      <PoActions className="row-actions">
                        <PoButton title="Editar" onClick={() => onEdit(a)}>
                          <i className="fa-solid fa-pen"></i>
                        </PoButton>
                        <PoButton title="Duplicar" onClick={() => onDuplicate(a)}>
                          <i className="fa-solid fa-copy"></i>
                        </PoButton>
                        <PoButton title="Desativar" className="danger" onClick={() => void handleDelete(a)}>
                          <i className="fa-solid fa-trash"></i>
                        </PoButton>
                      </PoActions>
                    </td>
                  </tr>
                )
              })}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={7}>
                    <div className="empty-state">
                      <i className="fa-solid fa-robot"></i>
                      {isFetching ? 'Carregando…' : 'Nenhum agente encontrado.'}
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
