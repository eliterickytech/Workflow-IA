import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useEffect, useMemo, useState } from 'react'
import { KpiCard, Panel } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateTechnology,
  useDeleteTechnology,
  useTechnologies,
  useUpdateTechnology,
  type CreateTechnologyPayload,
  type UpdateTechnologyPayload,
} from '../../hooks/useTechnologies'
import { useAuth } from '../../lib/auth'
import type { TechnologyDto } from '../../types/api'

const DEFAULT_COLOR = '#3aa0d1'
const DEFAULT_ICON = 'fa-cube'

function fmtDate(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

/** Chip visual de uma tecnologia (icone colorido + nome). Texto fica na cor do
 *  tema (contraste), so o icone recebe a cor da tecnologia. */
export function TechChip({ name, color, icon }: { name: string; color?: string | null; icon?: string | null }) {
  return (
    <span className="chip soft u-fs-12">
      <i className={`fa-solid ${icon || DEFAULT_ICON}`} style={{ color: color || undefined }}></i> {name}
    </span>
  )
}

export function TechnologiesPage() {
  const { isAdmin } = useAuth()
  const [statusFilter, setStatusFilter] = useState<string>('')
  const isActiveFilter = statusFilter === 'true' ? true : statusFilter === 'false' ? false : undefined
  const { data: technologies, isFetching, isLoading } = useTechnologies(isActiveFilter)

  const create = useCreateTechnology()
  const update = useUpdateTechnology()
  const del = useDeleteTechnology()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<TechnologyDto | null | undefined>(undefined)
  const isModalOpen = editing !== undefined

  const all = useMemo(() => technologies ?? [], [technologies])
  const kpis = useMemo(() => ({
    total: all.length,
    ativas: all.filter((t) => t.isActive).length,
    inativas: all.filter((t) => !t.isActive).length,
  }), [all])

  const onDelete = async (t: TechnologyDto) => {
    const ok = await confirm({
      title: 'Desativar tecnologia?',
      message: <>A tecnologia <b>{t.name}</b> será desativada. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(t.id)
      toast.success('Tecnologia desativada', `"${t.name}" não está mais disponível.`)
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
          <li>Tecnologias</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Tecnologias</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{kpis.total} registro{kpis.total !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
                <i className="fa-solid fa-plus"></i> Nova tecnologia
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-layer-group" iconColor="var(--fg3)">
          <div className="stat-kicker">Total de tecnologias</div>
          <div className="stat-value">{kpis.total}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-check" iconColor="var(--st-done)">
          <div className="stat-kicker">Ativas</div>
          <div className="stat-value u-t-done">{kpis.ativas}</div>
        </KpiCard>
        <KpiCard icon="fa-circle-xmark" iconColor="var(--st-failed)">
          <div className="stat-kicker">Inativas</div>
          <div className="stat-value u-t-failed">{kpis.inativas}</div>
        </KpiCard>
      </div>

      <Panel
        title="Lista"
        sub={`· ${kpis.total} registro${kpis.total !== 1 ? 's' : ''}`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">Todas</option>
              <option value="true">Apenas ativas</option>
              <option value="false">Apenas inativas</option>
            </PoSelect>
          </div>
        }
      >
        {isLoading && (
          <TableSkeleton rows={6} cols={['chip', 'text', 'chip', 'short', 'actions']} />
        )}
        {!isLoading && all.length === 0 && (
          <div className="u-empty-cell">Nenhuma tecnologia cadastrada.</div>
        )}

        {all.length > 0 && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Tecnologia</th>
                  <th>Descrição</th>
                  <th>Status</th>
                  <th>Criada em</th>
                  <th style={{ width: 120, textAlign: 'right' }}>Ações</th>
                </tr>
              </thead>
              <tbody>
                {all.map((t) => (
                  <tr key={t.id} className={!t.isActive ? 'row-warn' : undefined}>
                    <td>
                      <span className="u-pointer" onClick={() => setEditing(t)}>
                        <TechChip name={t.name} color={t.color} icon={t.icon} />
                      </span>
                    </td>
                    <td className="muted u-fs-12">{t.description || <span className="u-italic">—</span>}</td>
                    <td>
                      {t.isActive
                        ? <span className="u-fs-12 u-t-done"><i className="fa-solid fa-circle u-fs-9"></i> Ativa</span>
                        : <span className="u-fs-12 u-t-failed"><i className="fa-solid fa-circle u-fs-9"></i> Inativa</span>}
                    </td>
                    <td className="muted u-fs-12">{fmtDate(t.createdAt)}</td>
                    <td className="ta-r">
                      {isAdmin && (
                        <PoActions className="row-actions u-justify-end">
                          <PoButton className="btn-mini ghost xs" title="Editar" onClick={() => setEditing(t)}>
                            <i className="fa-solid fa-pen"></i>
                          </PoButton>
                          <PoButton
                            className="btn-mini ghost xs u-t-failed"
                            title="Desativar"
                            onClick={() => void onDelete(t)}
                            disabled={!t.isActive}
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
        <TechnologyFormModal
          technology={editing}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload: payload as UpdateTechnologyPayload })
              else await create.mutateAsync(payload as CreateTechnologyPayload)
              setEditing(undefined)
              toast.success(isEdit ? 'Tecnologia atualizada' : 'Tecnologia criada', `"${payload.name}" foi salvo.`)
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
  technology: TechnologyDto | null
  pending: boolean
  onClose: () => void
  onSave: (payload: CreateTechnologyPayload | UpdateTechnologyPayload) => void
}

function TechnologyFormModal({ technology, pending, onClose, onSave }: FormProps) {
  const isEdit = !!technology
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [color, setColor] = useState(DEFAULT_COLOR)
  const [icon, setIcon] = useState(DEFAULT_ICON)
  const [isActive, setIsActive] = useState(true)

  useEffect(() => {
    if (technology) {
      setName(technology.name)
      setDescription(technology.description ?? '')
      setColor(technology.color || DEFAULT_COLOR)
      setIcon(technology.icon || DEFAULT_ICON)
      setIsActive(technology.isActive)
    }
  }, [technology])

  const canSave = name.trim().length > 0

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!canSave) return
    const base = {
      name: name.trim(),
      description: description.trim() || null,
      color: color.trim() || null,
      icon: icon.trim() || null,
    }
    onSave(isEdit ? { ...base, isActive } : base)
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar tecnologia · ${technology?.name}` : 'Nova tecnologia'}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>
        <div className="modal-body u-col u-gap-14">
          <div className="u-col u-gap-4">
            <label className="form-label">Nome *</label>
            <PoInput
              className="form-input"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Ex.: Banco de Dados"
              autoFocus
              required
            />
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Descrição</label>
            <PoTextarea
              className="form-input"
              rows={2}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Para que serve / quando os agentes usam esta stack…"
            />
          </div>

          <div className="u-grid-2 u-gap-12">
            <div className="u-col u-gap-4">
              <label className="form-label">Cor</label>
              <div className="u-row u-items-center u-gap-6">
                <PoInput
                  type="color"
                  value={/^#[0-9a-fA-F]{6}$/.test(color) ? color : DEFAULT_COLOR}
                  onChange={(e) => setColor(e.target.value)}
                  style={{ width: 40, height: 32, padding: 0, border: 'none', background: 'none' }}
                  aria-label="Cor da tecnologia"
                />
                <PoInput
                  className="form-input mono"
                  value={color}
                  onChange={(e) => setColor(e.target.value)}
                  placeholder="#3fa037"
                />
              </div>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Ícone (Font Awesome)</label>
              <PoInput
                className="form-input mono"
                value={icon}
                onChange={(e) => setIcon(e.target.value)}
                placeholder="fa-database"
              />
            </div>
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Pré-visualização</label>
            <div><TechChip name={name || 'Tecnologia'} color={color} icon={icon} /></div>
          </div>

          {isEdit && (
            <label className="u-row u-items-center u-gap-6">
              <PoCheckbox type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
              <span className="u-fs-13">Ativa</span>
            </label>
          )}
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

