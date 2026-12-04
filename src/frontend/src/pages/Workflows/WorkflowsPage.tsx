import { PoBreadcrumb, PoButton, PoInput, PoBadge, PoTextarea } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateWorkflow,
  useDeactivateWorkflow,
  useSaveWorkflowGraph,
  useWorkflows,
} from '../../hooks/useWorkflows'
import {
  WORKFLOW_CONTEXT_GENERAL,
  WORKFLOW_TYPE_FULLGRAPH,
  type WorkflowDto,
} from '../../types/api'
import { WorkflowBuilder } from './WorkflowBuilder'
import { useAuth } from '../../lib/auth'

type CSSVars = React.CSSProperties & Record<`--${string}`, string>

const PALETTE = ['#0c9abe', '#7c5cff', '#e0699f', '#f0a63a', '#2bb673', '#e5604d', '#4a9df0', '#9b59b6']

function colorFor(seed: string): string {
  let h = 0
  for (let i = 0; i < seed.length; i++) h = (h * 31 + seed.charCodeAt(i)) >>> 0
  return PALETTE[h % PALETTE.length]
}

/** Tela de Workflows: catalogo dinamico (collection workflows) + builder de grafo. */
export function WorkflowsPage() {
  const { isAdmin } = useAuth()
  const { data: workflows, isFetching } = useWorkflows()
  const create = useCreateWorkflow()
  const saveGraph = useSaveWorkflowGraph()
  const deactivate = useDeactivateWorkflow()
  const confirm = useConfirm()
  const toast = useToast()

  const [openId, setOpenId] = useState<string | null>(null)
  const [creating, setCreating] = useState(false)
  const [search, setSearch] = useState('')

  const all = useMemo(() => workflows ?? [], [workflows])
  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase()
    if (!q) return all
    return all.filter((w) => w.name.toLowerCase().includes(q) || (w.description ?? '').toLowerCase().includes(q))
  }, [all, search])

  if (openId) {
    return <WorkflowBuilder workflowId={openId} onBack={() => setOpenId(null)} />
  }

  const onCreate = async (name: string, description: string) => {
    const created = await create.mutateAsync({
      name,
      description,
      type: WORKFLOW_TYPE_FULLGRAPH,
      context: WORKFLOW_CONTEXT_GENERAL,
      useRAG: true,
      enableCheckpoints: true,
      steps: [],
    })
    setCreating(false)
    setOpenId(created.id)
  }

  const onDuplicate = async (w: WorkflowDto) => {
    const created = await create.mutateAsync({
      name: `${w.name} (cópia)`,
      description: w.description,
      type: WORKFLOW_TYPE_FULLGRAPH,
      context: WORKFLOW_CONTEXT_GENERAL,
      useRAG: w.useRAG,
      enableCheckpoints: w.enableCheckpoints,
      steps: [],
    })
    if (w.steps.length) {
      const idMap = new Map(w.steps.map((s) => [s.id, crypto.randomUUID()]))
      await saveGraph.mutateAsync({
        id: created.id,
        payload: {
          steps: w.steps.map((s) => ({
            id: idMap.get(s.id)!,
            agentId: s.agentId,
            agentName: s.agentName,
            order: s.order,
            stepType: s.stepType,
            requiresApproval: s.requiresApproval,
            timeoutMinutes: s.timeoutMinutes,
            maxRetries: s.maxRetries,
            conditionalField: s.conditionalField,
            outputArtifactPath: s.outputArtifactPath,
            nextStepIdOnSuccess: s.nextStepIdOnSuccess ? idMap.get(s.nextStepIdOnSuccess) ?? null : null,
            nextStepIdOnFailure: s.nextStepIdOnFailure ? idMap.get(s.nextStepIdOnFailure) ?? null : null,
            routes: (s.routes ?? []).map((r) => ({
              ...r,
              targetStepId: idMap.get(r.targetStepId) ?? r.targetStepId,
            })),
            joinPolicy: s.joinPolicy ?? null,
          })),
        },
      })
    }
    setOpenId(created.id)
  }

  const onDeactivate = async (w: WorkflowDto) => {
    const ok = await confirm({
      title: 'Desativar workflow?',
      message: <>O workflow <b>{w.name}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await deactivate.mutateAsync(w.id)
      toast.success('Workflow desativado', `"${w.name}" saiu do catálogo.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Orquestração</li>
          <li>Workflows</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Workflows</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{all.length} workflow{all.length !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setCreating(true)}>
                <i className="fa-solid fa-plus"></i> Novo workflow
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="squad-toolbar">
        <div className="squad-search">
          <i className="fa-solid fa-magnifying-glass"></i>
          <PoInput className="form-input" placeholder="Buscar workflow…" value={search} onChange={(e) => setSearch(e.target.value)} />
        </div>
      </div>

      {filtered.length === 0 && (
        <div className="u-empty-cell">{search ? 'Nenhum workflow encontrado.' : 'Nenhum workflow ainda. Crie o primeiro.'}</div>
      )}

      <div className="wf-cards">
        {filtered.map((w) => (
          <div key={w.id} className={`wf-card${w.isActive ? '' : ' inactive'}`} style={{ '--wfc': colorFor(w.id) } as CSSVars}>
            <div className="wf-card-head">
              <PoBadge className="wf-badge" style={{ background: colorFor(w.id) }}>{w.steps.length}</PoBadge>
              <div className="wf-card-meta">
                <b>{w.name}</b>
                <small>{w.steps.length} passo{w.steps.length !== 1 ? 's' : ''}{w.requiresApproval ? ' · com aprovação' : ''}</small>
              </div>
              <div className="wf-card-actions">
                <PoButton title="Abrir" onClick={() => setOpenId(w.id)}><i className="fa-solid fa-pen"></i></PoButton>
                {isAdmin && (
                  <>
                    <PoButton title="Duplicar" onClick={() => onDuplicate(w)}><i className="fa-solid fa-copy"></i></PoButton>
                    <PoButton title="Desativar" className="danger" onClick={() => void onDeactivate(w)}><i className="fa-solid fa-trash"></i></PoButton>
                  </>
                )}
              </div>
            </div>
            <p className="wf-card-desc">{w.description || 'Sem descrição.'}</p>
          </div>
        ))}
      </div>

      {creating && <CreateWorkflowModal pending={create.isPending} onClose={() => setCreating(false)} onCreate={onCreate} />}
    </div>
  )
}

function CreateWorkflowModal({
  pending,
  onClose,
  onCreate,
}: {
  pending: boolean
  onClose: () => void
  onCreate: (name: string, description: string) => void
}) {
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!name.trim()) return
    onCreate(name.trim(), description.trim())
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1"><i className="fa-solid fa-diagram-project"></i> Novo workflow</h2>
          <PoButton type="button" className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>
        <div className="modal-body u-col u-gap-14">
          <div className="u-col u-gap-4">
            <label className="form-label">Nome *</label>
            <PoInput className="form-input" value={name} onChange={(e) => setName(e.target.value)} placeholder="Ex.: Correção de bug" autoFocus required />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">Descrição</label>
            <PoTextarea className="form-input" rows={3} value={description} onChange={(e) => setDescription(e.target.value)} placeholder="O que este workflow faz..." />
          </div>
        </div>
        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={pending}>Cancelar</PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={pending || !name.trim()}>
            {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Criando…</> : <><i className="fa-solid fa-arrow-right"></i> Criar e abrir</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
