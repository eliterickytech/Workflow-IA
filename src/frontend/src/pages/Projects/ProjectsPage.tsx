import { PoBreadcrumb, PoButton, PoSelect } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoCombo, PoTextareaField, PoTextField } from '../../components/po/Field'
import { PoGrid } from '../../components/po/Layout'
import { PoActions } from '../../components/po/Actions'
import { useEffect, useMemo, useState } from 'react'
import { KpiCard, Panel } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateProject,
  useDeleteProject,
  useProjects,
  useUpdateProject,
  type CreateProjectPayload,
  type UpdateProjectPayload,
} from '../../hooks/useProjects'
import { slugify } from '../../lib/slug'
import { useAuth } from '../../lib/auth'
import { REPOSITORY_PROVIDERS, TRACKER_PROVIDERS, type ProjectDto } from '../../types/api'

function fmtDate(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

export function ProjectsPage() {
  const { isAdmin } = useAuth()
  const { data: projects, isFetching, isLoading } = useProjects()
  const [statusFilter, setStatusFilter] = useState<string>('')

  const create = useCreateProject()
  const update = useUpdateProject()
  const del = useDeleteProject()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<ProjectDto | null | undefined>(undefined)
  const isModalOpen = editing !== undefined

  const all = useMemo(() => projects ?? [], [projects])
  const kpis = useMemo(() => ({
    total: all.length,
    ativos: all.filter((p) => p.isActive).length,
    inativos: all.filter((p) => !p.isActive).length,
  }), [all])

  const rows = useMemo(() => {
    if (statusFilter === 'true') return all.filter((p) => p.isActive)
    if (statusFilter === 'false') return all.filter((p) => !p.isActive)
    return all
  }, [all, statusFilter])

  const onDelete = async (p: ProjectDto) => {
    const ok = await confirm({
      title: 'Desativar projeto?',
      message: <>O projeto <b>{p.name}</b> será desativado. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(p.id)
      toast.success('Projeto desativado', `"${p.name}" não está mais disponível.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Projetos</li>
          <li>Projetos</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Projetos</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{kpis.total} registro{kpis.total !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
                <i className="fa-solid fa-plus"></i> Novo projeto
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-folder-open" iconColor="var(--fg3)">
          <div className="stat-kicker">Total de projetos</div>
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

      <Panel
        title="Lista"
        sub={`· ${rows.length} registro${rows.length !== 1 ? 's' : ''}`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">Todos</option>
              <option value="true">Apenas ativos</option>
              <option value="false">Apenas inativos</option>
            </PoSelect>
          </div>
        }
      >
        {isLoading && (
          <TableSkeleton rows={6} cols={['text', 'short', 'text', 'chip', 'short', 'actions']} />
        )}
        {!isLoading && rows.length === 0 && (
          <div className="u-empty-cell">Nenhum projeto cadastrado.</div>
        )}

        {rows.length > 0 && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Nome</th>
                  <th>Slug</th>
                  <th>Funcionalidade</th>
                  <th>Status</th>
                  <th>Criado em</th>
                  <th style={{ width: 120, textAlign: 'right' }}>Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((p) => (
                  <tr key={p.id} className={!p.isActive ? 'row-warn' : undefined}>
                    <td>
                      <span className="issue-link u-pointer" onClick={() => setEditing(p)}>{p.name}</span>
                    </td>
                    <td className="muted u-fs-12 mono">{p.slug}</td>
                    <td className="muted u-fs-12">{p.description || <span className="u-italic">—</span>}</td>
                    <td>
                      {p.isActive
                        ? <span className="u-fs-12 u-t-done"><i className="fa-solid fa-circle u-fs-9"></i> Ativo</span>
                        : <span className="u-fs-12 u-t-failed"><i className="fa-solid fa-circle u-fs-9"></i> Inativo</span>}
                    </td>
                    <td className="muted u-fs-12">{fmtDate(p.createdAt)}</td>
                    <td className="ta-r">
                      {isAdmin && (
                        <PoActions className="row-actions u-justify-end">
                          <PoButton className="btn-mini ghost xs" title="Editar" onClick={() => setEditing(p)}>
                            <i className="fa-solid fa-pen"></i>
                          </PoButton>
                          <PoButton
                            className="btn-mini ghost xs u-t-failed"
                            title="Desativar"
                            onClick={() => void onDelete(p)}
                            disabled={!p.isActive}
                          >
                            <i className="fa-solid fa-trash"></i>
                          </PoButton>
                        </PoActions>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        )}
      </Panel>

      {isModalOpen && (
        <ProjectFormModal
          project={editing}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload: payload as UpdateProjectPayload })
              else await create.mutateAsync(payload as CreateProjectPayload)
              setEditing(undefined)
              toast.success(isEdit ? 'Projeto atualizado' : 'Projeto criado', `"${payload.name}" foi salvo.`)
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
  project: ProjectDto | null
  pending: boolean
  onClose: () => void
  onSave: (payload: CreateProjectPayload | UpdateProjectPayload) => void
}

function ProjectFormModal({ project, pending, onClose, onSave }: FormProps) {
  const isEdit = !!project
  const [name, setName] = useState('')
  const [slug, setSlug] = useState('')
  const [slugTouched, setSlugTouched] = useState(false)
  const [description, setDescription] = useState('')
  const [tracker, setTracker] = useState('')
  const [repository, setRepository] = useState('')

  useEffect(() => {
    if (project) {
      setName(project.name)
      setSlug(project.slug)
      setDescription(project.description ?? '')
      setTracker(project.tracker ?? '')
      setRepository(project.repository ?? '')
      setSlugTouched(true)
    }
  }, [project])

  const onNameChange = (v: string) => {
    setName(v)
    if (!isEdit && !slugTouched) setSlug(slugify(v))
  }

  const slugValid = /^[a-z0-9-]+$/.test(slug)
  const canSave = name.trim().length > 0 && description.trim().length > 0 && (isEdit || slugValid)

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!canSave) return
    // RIC-281: texto vazio limpa a capacidade no backend; por isso vai '' e nao undefined.
    const capabilities = { tracker, repository }
    if (isEdit) {
      onSave({ name: name.trim(), description: description.trim(), ...capabilities })
    } else {
      onSave({ name: name.trim(), slug, description: description.trim(), ...capabilities })
    }
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar projeto · ${project?.name}` : 'Novo projeto'}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>
        <div className="modal-body u-col u-gap-14">
          <PoTextField
            label="Nome do projeto"
            className="form-input"
            value={name}
            onChange={(e) => onNameChange(e.target.value)}
            placeholder="Ex.: HR PeopleBudget"
            autoFocus
            required
          />
          <PoTextField
            label="Slug (identificador)"
            className="form-input mono"
            value={slug}
            disabled={isEdit}
            onChange={(e) => { setSlug(e.target.value); setSlugTouched(true) }}
            placeholder="hr-peoplebudget"
            required={!isEdit}
            help={isEdit ? 'O slug não pode ser alterado após a criação.' : 'Gerado a partir do nome; pode ajustar.'}
            error={!isEdit && !slugValid && slug.length > 0 ? 'Use apenas letras minúsculas, números e hífens.' : undefined}
          />
          <PoTextareaField
            label="Funcionalidade do projeto"
            className="form-input"
            rows={3}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Para que serve este projeto…"
            required
          />
          {/* RIC-281: capacidades do projeto. Decidem quais skills ele recebe (ex.: tracker:jira). */}
          <PoGrid>
            <PoCombo label="Rastreador de issues" help="Define quais skills de tracker o projeto recebe (Jira ou Linear, nunca os dois)." className="form-input" value={tracker} onChange={(e) => setTracker(e.target.value)}>
              <option value="">Não declarado</option>
              {TRACKER_PROVIDERS.map((p) => (
                <option key={p} value={p}>{p}</option>
              ))}
            </PoCombo>
            <PoCombo label="Repositório de código" help="Define as skills de PR e branch que o projeto recebe." className="form-input" value={repository} onChange={(e) => setRepository(e.target.value)}>
              <option value="">Não declarado</option>
              {REPOSITORY_PROVIDERS.map((p) => (
                <option key={p} value={p}>{p}</option>
              ))}
            </PoCombo>
          </PoGrid>
        </div>
        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={pending}>Cancelar</PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={pending || !canSave}>
            {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
