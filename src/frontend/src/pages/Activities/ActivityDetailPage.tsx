import { PoBreadcrumb, PoButton } from '../../components/po/Controls'
import { useEffect, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import {
  useActivity,
  useSubProjects,
  useUpdateActivitySubProjects,
} from '../../hooks/useActivities'
import { LaunchCliModal } from './LaunchCliModal'
import { ActivityTimelinePanel } from './ActivityTimelinePanel'
import { WorkflowDetailsModal } from './WorkflowDetailsModal'
import { useExecution, useExecutions } from '../../hooks/useExecutions'
import { Panel } from '../../components/widgets/Widgets'
import { useToast } from '../../components/feedback/Feedback'
import { statusLabel } from '../../lib/i18n'
import { TokensValue } from '../../components/widgets/TokensValue'
import { activityTokens } from '../../lib/tokens'

function fmtDate(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

export function ActivityDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data: activity, isLoading, isError } = useActivity(id)
  // Sub-projetos filtrados pelo projeto pai da Activity.
  const { data: subProjects } = useSubProjects(activity?.projectId)
  const updateSubProjects = useUpdateActivitySubProjects()
  const toast = useToast()
  const [launchOpen, setLaunchOpen] = useState(false)
  const [workflowOpen, setWorkflowOpen] = useState(false)
  const [editingImpacto, setEditingImpacto] = useState(false)
  const [draftSubIds, setDraftSubIds] = useState<string[]>([])
  // Ultima execucao buscada direto do backend (mais recente primeiro), para nao
  // depender do campo denormalizado lastExecutionId — assim toda atividade que ja
  // iniciou exibe obrigatoriamente sua ultima execucao.
  const { data: execPage, isLoading: execLoading } = useExecutions({ activityId: id, page: 1, pageSize: 1 })
  const lastExecSummary = execPage?.items?.[0] ?? null
  const lastExecId = lastExecSummary?.id ?? activity?.lastExecutionId ?? null
  const { data: lastExecution } = useExecution(lastExecId)

  useEffect(() => {
    if (activity) setDraftSubIds(activity.subProjectIds ?? [])
  }, [activity])

  const sorted = useMemo(() => {
    if (!subProjects) return []
    return [...subProjects].sort((a, b) => a.name.localeCompare(b.name))
  }, [subProjects])

  const toggleSub = (idx: string) => {
    setDraftSubIds((cur) => cur.includes(idx) ? cur.filter((x) => x !== idx) : [...cur, idx])
  }

  const saveImpacto = async () => {
    if (!activity) return
    try {
      await updateSubProjects.mutateAsync({ id: activity.id, subProjectIds: draftSubIds })
      setEditingImpacto(false)
      toast.success('Impacto atualizado', 'Os subprojetos da atividade foram salvos.')
    } catch {
      toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
    }
  }

  if (isLoading) return <div className="page-head"><div>Carregando…</div></div>
  if (isError || !activity) return <div className="page-head"><div>Atividade não encontrada.</div></div>

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orchestrator</li>
          <li onClick={() => navigate('/activities')} className="u-pointer">Atividades</li>
          <li>{activity.code}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">{activity.code} — {activity.title}</h1>
          <div className="u-row u-gap-10">
            {lastExecId && (
              <PoButton
                className="btn-mini ghost"
                onClick={() => navigate(`/activities/${activity.id}/live`)}
                title="Acompanhar a execucao ao vivo (etapas, checklist e aprovacoes)"
              >
                <i className="fa-solid fa-tower-broadcast"></i> Ver ao vivo
              </PoButton>
            )}
            <PoButton className="btn-mini brand" onClick={() => setLaunchOpen(true)} disabled={!activity.isActive}>
              <i className="fa-solid fa-play"></i> Executar
            </PoButton>
          </div>
        </div>
      </div>

      <div className="u-grid-2 u-gap-12">
        <Panel title="Informações">
          <div className="form-stack muted u-fs-13 u-mt-4">
            <div className="kv-row"><label>Projeto: </label><b>{activity.projectName ?? '—'}</b></div>
            <div className="kv-row">
              <label>Workflow: </label>
              <PoButton
                type="button"
                className="btn-link u-fs-13"
                onClick={() => setWorkflowOpen(true)}
                disabled={!activity.workflowName}
                title="Abrir detalhes do workflow"
              >
                <i className="fa-solid fa-diagram-project"></i> Ver workflow
              </PoButton>
            </div>
            <div className="kv-row"><label>Sprint: </label><b>{activity.sprint || '—'}</b></div>
            <div className="kv-row"><label>Criada em: </label><b>{fmtDate(activity.createdAt)}</b></div>
            <div className="kv-row"><label>Criado por: </label><b>{activity.createdBy}</b></div>
            <div className="kv-row"><label>Situação: </label><b>{activity.isActive ? 'Ativa' : 'Inativa'}</b></div>
            {activity.description && (
              <div className="u-mt-8">
                <label className="form-label">Descrição / Contexto</label>
                <div className="muted u-fs-13 u-mt-4 u-pre-wrap">
                  {activity.description}
                </div>
              </div>
            )}
          </div>
        </Panel>

        <Panel
          title="Subprojetos impactados"
          actions={
            !editingImpacto ? (
              <PoButton className="btn-mini ghost" onClick={() => setEditingImpacto(true)}>
                <i className="fa-solid fa-pen"></i> Declarar / editar
              </PoButton>
            ) : (
              <div className="u-row u-gap-6">
                <PoButton className="btn-mini ghost" onClick={() => { setEditingImpacto(false); setDraftSubIds(activity.subProjectIds ?? []) }} disabled={updateSubProjects.isPending}>Cancelar</PoButton>
                <PoButton className="btn-mini brand" onClick={saveImpacto} disabled={updateSubProjects.isPending}>
                  {updateSubProjects.isPending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
                </PoButton>
              </div>
            )
          }
        >
          {!editingImpacto && (
            <div className="u-row u-wrap u-gap-6">
              {(activity.subProjectNames ?? []).length === 0 && (
                <span className="muted u-fs-12 u-italic">
                  Nenhum subprojeto declarado. O Arquiteto de Sistemas declara aqui no Round 1 da Mesa Redonda.
                </span>
              )}
              {activity.subProjectNames?.map((name) => (
                <span key={name} className="chip soft">{name}</span>
              ))}
            </div>
          )}
          {editingImpacto && (
            <div className="u-row u-wrap u-gap-6">
              {sorted.map((sp) => {
                const selected = draftSubIds.includes(sp.id)
                return (
                  <PoButton
                    key={sp.id}
                    type="button"
                    onClick={() => toggleSub(sp.id)}
                    className={`chip${selected ? ' chip-on' : ''}`}
                  >
                    {selected && <i className="fa-solid fa-check"></i>}
                    {sp.name}
                  </PoButton>
                )
              })}
            </div>
          )}
        </Panel>
      </div>

      <div className="u-mt-12">
        <Panel title="Consumo">
          {activity.executionCount ? (
            <div className="u-row u-gap-18 u-fs-13 u-items-center u-wrap" data-testid="activity-consumption">
              <div><label className="form-label">Tokens</label><b className="mono"><TokensValue value={activityTokens(activity)} /></b></div>
              <div><label className="form-label">Execuções</label><b className="mono">{activity.executionCount}</b></div>
            </div>
          ) : (
            <div className="muted u-fs-13">Sem execução: nenhum consumo registrado.</div>
          )}
        </Panel>
      </div>

      <div className="u-mt-12">
        <ActivityTimelinePanel activityId={activity.id} lastExecutionId={lastExecId} />
      </div>

      <div className="u-mt-12">
      <Panel title="Última execução">
        {lastExecId ? (
          <div className="u-row u-gap-18 u-fs-13 u-items-center u-wrap">
            <div><label className="form-label">Situação</label><b>{statusLabel(lastExecSummary?.status ?? activity.lastExecutionStatus)}</b></div>
            <div><label className="form-label">Iniciada em</label><b>{fmtDate(lastExecSummary?.startedAt ?? activity.lastExecutionStartedAt)}</b></div>
            <div><label className="form-label">Concluída em</label><b>{fmtDate(lastExecSummary?.completedAt ?? activity.lastExecutionCompletedAt)}</b></div>
            {lastExecSummary && lastExecSummary.stepsTotal > 0 && (
              <div><label className="form-label">Progresso</label><b className="mono">{lastExecSummary.stepsDone}/{lastExecSummary.stepsTotal}</b></div>
            )}
          </div>
        ) : execLoading ? (
          <div className="muted u-fs-13"><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Carregando…</div>
        ) : (
          <div className="muted u-fs-13">Nenhuma execução registrada ainda.</div>
        )}
      </Panel>
      </div>

      {launchOpen && (
        <LaunchCliModal activity={activity} onClose={() => setLaunchOpen(false)} />
      )}

      {workflowOpen && (
        <WorkflowDetailsModal
          workflowName={activity.workflowName ?? '—'}
          plannedSteps={lastExecution?.plannedSteps ?? []}
          onClose={() => setWorkflowOpen(false)}
        />
      )}
    </div>
  )
}
