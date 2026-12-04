import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoTextarea } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useEffect, useMemo, useState } from 'react'
import { KpiCard, Panel } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { FolderPicker } from '../../components/widgets/FolderPicker'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { useSubProjects } from '../../hooks/useActivities'
import { useProjects } from '../../hooks/useProjects'
import { useTechnologies } from '../../hooks/useTechnologies'
import {
  useCreateSubProject,
  useDeleteSubProject,
  useSetDefaultSubProject,
  useUpdateSubProject,
  type CreateSubProjectPayload,
  type UpdateSubProjectPayload,
} from '../../hooks/useSubProjects'
import { useNavigate } from 'react-router-dom'
import { slugify } from '../../lib/slug'
import { useAuth } from '../../lib/auth'
import { TechChip } from '../Technologies/TechnologiesPage'
import type { ProjectDto, SubProjectDto, TechnologyDto } from '../../types/api'

export function SubProjectsPage() {
  const { isAdmin } = useAuth()
  const { data: projects } = useProjects()
  const { data: technologies } = useTechnologies()
  const [projectFilter, setProjectFilter] = useState<string>('')
  const [statusFilter, setStatusFilter] = useState<string>('')

  const { data: subProjects, isFetching, isLoading } = useSubProjects(projectFilter || undefined)

  const create = useCreateSubProject()
  const update = useUpdateSubProject()
  const del = useDeleteSubProject()
  const setDefault = useSetDefaultSubProject()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<SubProjectDto | null | undefined>(undefined)
  const isModalOpen = editing !== undefined
  const navigate = useNavigate()

  const projectName = useMemo(() => {
    const map = new Map((projects ?? []).map((p) => [p.id, p.name]))
    return (id: string) => map.get(id) ?? id
  }, [projects])

  const techById = useMemo(() => {
    const map = new Map((technologies ?? []).map((t) => [t.id, t]))
    return (id: string | null | undefined) => (id ? map.get(id) ?? null : null)
  }, [technologies])

  const all = useMemo(() => subProjects ?? [], [subProjects])
  const kpis = useMemo(() => ({
    total: all.length,
    ativos: all.filter((s) => s.isActive).length,
    inativos: all.filter((s) => !s.isActive).length,
  }), [all])

  const rows = useMemo(() => {
    if (statusFilter === 'true') return all.filter((s) => s.isActive)
    if (statusFilter === 'false') return all.filter((s) => !s.isActive)
    return all
  }, [all, statusFilter])

  /** Marca o subprojeto como padrao do projeto. A troca do anterior e feita pelo
   *  backend (invariante de exatamente um), entao aqui basta recarregar a lista. */
  const onSetDefault = async (s: SubProjectDto) => {
    try {
      await setDefault.mutateAsync(s.id)
      toast.success('Padrão definido', `"${s.name}" agora é o subprojeto padrão do projeto.`)
    } catch {
      toast.error('Falha ao definir padrão', 'Tente novamente em instantes.')
    }
  }

  const onDelete = async (s: SubProjectDto) => {
    const ok = await confirm({
      title: 'Desativar subprojeto?',
      message: <>O subprojeto <b>{s.name}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(s.id)
      toast.success('Subprojeto desativado', `"${s.name}" não está mais disponível.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  const noProjects = (projects ?? []).length === 0

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Projetos</li>
          <li>Subprojetos</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Subprojetos</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{kpis.total} registro{kpis.total !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton
                className="btn-mini brand"
                onClick={() => setEditing(null)}
                disabled={noProjects}
                title={noProjects ? 'Cadastre um projeto antes' : 'Novo subprojeto'}
              >
                <i className="fa-solid fa-plus"></i> Novo subprojeto
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-code-branch" iconColor="var(--fg3)">
          <div className="stat-kicker">Total de subprojetos</div>
          <div className="stat-value">{kpis.total}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-check" iconColor="var(--st-done)">
          <div className="stat-kicker">Ativos</div>
          <div className="stat-value u-t-done">{kpis.ativos}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-xmark" iconColor="var(--st-failed)">
          <div className="stat-kicker">Inativos</div>
          <div className="stat-value u-t-failed">{kpis.inativos}</div>
        </KpiCard>
      </div>

      {noProjects && (
        <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
          <i className="fa-solid fa-circle-info"></i>&nbsp;
          Nenhum projeto cadastrado. Crie um projeto antes de adicionar subprojetos.
        </div>
      )}

      <Panel
        title="Lista"
        sub={`· ${rows.length} registro${rows.length !== 1 ? 's' : ''}`}
        actions={
          <div className="crud-filters u-row u-gap-6">
            <PoSelect className="crud-select" value={projectFilter} onChange={(e) => setProjectFilter(e.target.value)}>
              <option value="">Todos os projetos</option>
              {(projects ?? []).map((p) => (
                <option key={p.id} value={p.id}>{p.name}</option>
              ))}
            </PoSelect>
            <PoSelect className="crud-select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">Todos</option>
              <option value="true">Apenas ativos</option>
              <option value="false">Apenas inativos</option>
            </PoSelect>
          </div>
        }
      >
        {isLoading && (
          <TableSkeleton rows={6} cols={['text', 'text', 'chip', 'text', 'chip', 'actions']} />
        )}
        {!isLoading && rows.length === 0 && (
          <div className="u-empty-cell">Nenhum subprojeto cadastrado.</div>
        )}

        {rows.length > 0 && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Nome</th>
                  <th>Projeto</th>
                  <th>Tecnologia</th>
                  <th>Pasta física</th>
                  <th>Padrão</th>
                  <th>Status</th>
                  <th style={{ width: 120, textAlign: 'right' }}>Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((s) => (
                  <tr key={s.id} className={!s.isActive ? 'row-warn' : undefined}>
                    <td>
                      <span className="issue-link u-pointer" onClick={() => setEditing(s)}>{s.name}</span>
                    </td>
                    <td className="muted u-fs-12">{projectName(s.projectId)}</td>
                    <td>
                      {(() => {
                        const t = techById(s.technologyId)
                        return t
                          ? <TechChip name={t.name} color={t.color} icon={t.icon} />
                          : <span className="muted u-italic u-fs-12">—</span>
                      })()}
                    </td>
                    <td className="muted u-fs-12 mono">{s.repoPath || <span className="u-italic">—</span>}</td>
                    <td>
                      {s.isDefault
                        ? <span className="chip soft u-fs-12"><i className="fa-solid fa-star"></i> padrão</span>
                        : isAdmin && s.isActive
                          ? (
                            <PoButton
                              className="btn-mini ghost xs"
                              title="Definir como padrão do projeto"
                              onClick={() => void onSetDefault(s)}
                              disabled={setDefault.isPending}
                            >
                              <i className="fa-regular fa-star"></i> definir
                            </PoButton>
                          )
                          : <span className="muted">—</span>}
                    </td>
                    <td>
                      {s.isActive
                        ? <span className="u-fs-12 u-t-done"><i className="fa-solid fa-circle u-fs-9"></i> Ativo</span>
                        : <span className="u-fs-12 u-t-failed"><i className="fa-solid fa-circle u-fs-9"></i> Inativo</span>}
                    </td>
                    <td className="ta-r">
                      <PoActions className="row-actions u-justify-end">
                        <PoButton className="btn-mini ghost xs" title="Instrucoes & Diagramas" onClick={() => navigate(`/sub_projects/${s.id}/content`)}>
                          <i className="fa-solid fa-book"></i>
                        </PoButton>
                        {isAdmin && (
                          <>
                            <PoButton className="btn-mini ghost xs" title="Editar" onClick={() => setEditing(s)}>
                              <i className="fa-solid fa-pen"></i>
                            </PoButton>
                            <PoButton
                              className="btn-mini ghost xs u-t-failed"
                              title="Desativar"
                              onClick={() => void onDelete(s)}
                              disabled={!s.isActive}
                            >
                              <i className="fa-solid fa-trash"></i>
                            </PoButton>
                          </>
                        )}
                      </PoActions>
                    </td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        )}
      </Panel>

      {isModalOpen && (
        <SubProjectFormModal
          subProject={editing}
          projects={projects ?? []}
          technologies={technologies ?? []}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload: payload as UpdateSubProjectPayload })
              else await create.mutateAsync(payload as CreateSubProjectPayload)
              setEditing(undefined)
              toast.success(isEdit ? 'Subprojeto atualizado' : 'Subprojeto criado', `"${payload.name}" foi salvo.`)
            } catch {
              toast.error('Falha ao salvar', 'Verifique os dados e tente novamente.')
            }
          }}
          pending={create.isPending || update.isPending}
        />
      )}
    </div>
  )
}

interface FormProps {
  subProject: SubProjectDto | null
  projects: ProjectDto[]
  technologies: TechnologyDto[]
  pending: boolean
  onClose: () => void
  onSave: (payload: CreateSubProjectPayload | UpdateSubProjectPayload) => void
}

function SubProjectFormModal({ subProject, projects, technologies, pending, onClose, onSave }: FormProps) {
  const isEdit = !!subProject
  const [projectId, setProjectId] = useState('')
  const [name, setName] = useState('')
  const [slug, setSlug] = useState('')
  const [slugTouched, setSlugTouched] = useState(false)
  const [description, setDescription] = useState('')
  const [technologyId, setTechnologyId] = useState('')
  const [repoPath, setRepoPath] = useState('')
  const [pickerOpen, setPickerOpen] = useState(false)

  useEffect(() => {
    if (subProject) {
      setProjectId(subProject.projectId)
      setName(subProject.name)
      setSlug(subProject.slug)
      setDescription(subProject.description ?? '')
      setTechnologyId(subProject.technologyId ?? '')
      setRepoPath(subProject.repoPath ?? '')
      setSlugTouched(true)
    } else if (projects.length === 1) {
      setProjectId(projects[0].id)
    }
  }, [subProject, projects])

  const onNameChange = (v: string) => {
    setName(v)
    if (!isEdit && !slugTouched) setSlug(slugify(v))
  }

  const slugValid = /^[a-z0-9-]+$/.test(slug)
  const canSave =
    name.trim().length > 0 &&
    description.trim().length > 0 &&
    projectId.length > 0 &&
    (isEdit || slugValid)

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!canSave) return
    const technologyVal = technologyId || null
    const repoVal = repoPath.trim() || null
    if (isEdit) {
      onSave({ name: name.trim(), description: description.trim(), technologyId: technologyVal, repoPath: repoVal, projectId })
    } else {
      onSave({
        name: name.trim(),
        slug,
        description: description.trim(),
        projectId,
        technologyId: technologyVal,
        repoPath: repoVal,
      })
    }
  }

  return (
    <>
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-620" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar subprojeto · ${subProject?.name}` : 'Novo subprojeto'}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>
        <div className="modal-body u-col u-gap-14">
          <div className="u-col u-gap-4">
            <label className="form-label">Projeto *</label>
            <PoSelect
              className="form-input"
              value={projectId}
              onChange={(e) => setProjectId(e.target.value)}
              required
            >
              <option value="">Selecione o projeto…</option>
              {projects.map((p) => (
                <option key={p.id} value={p.id}>{p.name}{p.isActive ? '' : ' (inativo)'}</option>
              ))}
            </PoSelect>
          </div>

          <div className="u-grid-2 u-gap-12">
            <div className="u-col u-gap-4">
              <label className="form-label">Nome do subprojeto *</label>
              <PoInput
                className="form-input"
                value={name}
                onChange={(e) => onNameChange(e.target.value)}
                placeholder="Ex.: hr-peoplebudget-ui"
                autoFocus
                required
              />
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Slug (identificador) *</label>
              {isEdit ? (
                <PoInput className="form-input mono" value={slug} disabled />
              ) : (
                <PoInput
                  className="form-input mono"
                  value={slug}
                  onChange={(e) => { setSlug(e.target.value); setSlugTouched(true) }}
                  placeholder="hr-peoplebudget-ui"
                  required
                />
              )}
            </div>
          </div>
          {!isEdit && !slugValid && slug.length > 0 && (
            <span className="form-hint u-t-failed">
              <i className="fa-solid fa-triangle-exclamation u-mr-6"></i>
              Slug deve conter apenas letras minúsculas, números e hífens.
            </span>
          )}

          <div className="u-col u-gap-4">
            <label className="form-label">Funcionalidade do subprojeto *</label>
            <PoTextarea
              className="form-input"
              rows={3}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Descreva para que o subprojeto serve — orienta o agente sobre o contexto."
              required
            />
          </div>

          <div className="u-grid-2 u-gap-12">
            <div className="u-col u-gap-4">
              <label className="form-label">Tecnologia</label>
              <PoSelect className="form-input" value={technologyId} onChange={(e) => setTechnologyId(e.target.value)}>
                <option value="">— não definida —</option>
                {technologies.map((t) => (
                  <option key={t.id} value={t.id}>{t.name}{t.isActive ? '' : ' (inativa)'}</option>
                ))}
              </PoSelect>
              <span className="form-hint">Catálogo gerenciável em Tecnologias; orienta o agente sobre a stack.</span>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Pasta física</label>
              <div className="u-row u-gap-6 u-items-center">
                <PoInput
                  className="form-input mono"
                  style={{ flex: 1, minWidth: 0 }}
                  value={repoPath}
                  onChange={(e) => setRepoPath(e.target.value)}
                  placeholder="../hr-peoplebudget-ui"
                />
                <PoButton type="button" className="btn-mini ghost" title="Procurar pasta" onClick={() => setPickerOpen(true)}>
                  <i className="fa-solid fa-folder-open"></i> Procurar
                </PoButton>
              </div>
              <span className="form-hint">Caminho onde o agente inicia o desenvolvimento.</span>
            </div>
          </div>
        </div>
        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={pending}>Cancelar</PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={pending || !canSave}>
            {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        </div>
      </form>
    </div>
    <FolderPicker
      open={pickerOpen}
      onClose={() => setPickerOpen(false)}
      onSelect={(rel) => { setRepoPath(rel); setPickerOpen(false) }}
    />
    </>
  )
}
