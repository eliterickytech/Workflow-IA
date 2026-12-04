import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useEffect, useMemo, useState } from 'react'
import { KpiCard, Panel } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateRole,
  useDeleteRole,
  useRoles,
  useUpdateRole,
  type CreateRolePayload,
  type UpdateRolePayload,
} from '../../hooks/useRoles'
import { useAuth } from '../../lib/auth'
import type { RoleDto } from '../../types/api'

const DEFAULT_COLOR = '#0c9abe'
const DEFAULT_ICON = 'fa-user-tag'

// Perfis de RBAC associaveis a uma funcao (RIC-107). Os codes sao o contrato do
// backend (ProfileResolver); sem perfil associado a funcao cai no default-deny
// (usuario ve apenas Painel + Configuracao Pessoal).
const PROFILE_OPTIONS = [
  { value: '', label: 'Sem perfil — acesso mínimo' },
  { value: 'administrador-global', label: 'Administrador Global' },
  { value: 'administrador', label: 'Administrador' },
  { value: 'gestor', label: 'Gestor' },
  { value: 'desenvolvedor', label: 'Desenvolvedor' },
  { value: 'qa', label: 'QA' },
  { value: 'product-owner', label: 'Product Owner' },
] as const

function profileLabel(code: string | null | undefined) {
  return PROFILE_OPTIONS.find((o) => o.value === (code ?? ''))?.label ?? code ?? ''
}

function fmtDate(iso: string | null | undefined) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

/** Chip visual de uma funcao (icone colorido + nome). */
export function RoleChip({ name, color, icon }: { name: string; color?: string | null; icon?: string | null }) {
  return (
    <span className="chip soft u-fs-12">
      <i className={`fa-solid ${icon || DEFAULT_ICON}`} style={{ color: color || undefined }}></i> {name}
    </span>
  )
}

export function RolesPage() {
  const { isAdmin } = useAuth()
  const [statusFilter, setStatusFilter] = useState<string>('')
  const isActiveFilter = statusFilter === 'true' ? true : statusFilter === 'false' ? false : undefined
  const { data: roles, isFetching, isLoading } = useRoles(isActiveFilter)

  const create = useCreateRole()
  const update = useUpdateRole()
  const del = useDeleteRole()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<RoleDto | null | undefined>(undefined)
  const isModalOpen = editing !== undefined

  const all = useMemo(() => roles ?? [], [roles])
  const kpis = useMemo(() => ({
    total: all.length,
    ativas: all.filter((r) => r.isActive).length,
    inativas: all.filter((r) => !r.isActive).length,
  }), [all])

  const onDelete = async (r: RoleDto) => {
    const ok = await confirm({
      title: 'Desativar função?',
      message: <>A função <b>{r.name}</b> será desativada. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(r.id)
      toast.success('Função desativada', `"${r.name}" não está mais disponível.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Usuários</li>
          <li>Funções</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Funções</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{kpis.total} registro{kpis.total !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
                <i className="fa-solid fa-plus"></i> Nova função
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-user-tag" iconColor="var(--fg3)">
          <div className="stat-kicker">Total de funções</div>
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
          <TableSkeleton rows={4} cols={['chip', 'text', 'chip', 'chip', 'short', 'actions']} />
        )}
        {!isLoading && all.length === 0 && (
          <div className="u-empty-cell">Nenhuma função cadastrada.</div>
        )}

        {all.length > 0 && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Função</th>
                  <th>Descrição</th>
                  <th>Perfil de acesso</th>
                  <th>Status</th>
                  <th>Criada em</th>
                  <th style={{ width: 120, textAlign: 'right' }}>Ações</th>
                </tr>
              </thead>
              <tbody>
                {all.map((r) => (
                  <tr key={r.id} className={!r.isActive ? 'row-warn' : undefined}>
                    <td>
                      <span className="u-pointer" onClick={() => setEditing(r)}>
                        <RoleChip name={r.name} color={r.color} icon={r.icon} />
                      </span>
                    </td>
                    <td className="muted u-fs-12">{r.description || <span className="u-italic">—</span>}</td>
                    <td>
                      {r.profile ? (
                        <span className="chip soft u-fs-12">
                          <i className="fa-solid fa-shield-halved"></i> {profileLabel(r.profile)}
                        </span>
                      ) : (
                        <span className="u-fs-12 u-t-failed" title="Usuários apenas com esta função ficam restritos ao Painel e à Configuração Pessoal.">
                          <i className="fa-solid fa-triangle-exclamation"></i> Sem perfil (mínimo)
                        </span>
                      )}
                    </td>
                    <td>
                      {r.isActive
                        ? <span className="u-fs-12 u-t-done"><i className="fa-solid fa-circle u-fs-9"></i> Ativa</span>
                        : <span className="u-fs-12 u-t-failed"><i className="fa-solid fa-circle u-fs-9"></i> Inativa</span>}
                    </td>
                    <td className="muted u-fs-12">{fmtDate(r.createdAt)}</td>
                    <td>
                      {isAdmin && (
                        <PoActions className="row-actions u-justify-end">
                          <PoButton className="btn-mini ghost xs" title="Editar" onClick={() => setEditing(r)}>
                            <i className="fa-solid fa-pen"></i>
                          </PoButton>
                          <PoButton
                            className="btn-mini ghost xs u-t-failed"
                            title="Desativar"
                            onClick={() => void onDelete(r)}
                            disabled={!r.isActive}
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
        <RoleFormModal
          role={editing}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload: payload as UpdateRolePayload })
              else await create.mutateAsync(payload as CreateRolePayload)
              setEditing(undefined)
              toast.success(isEdit ? 'Função atualizada' : 'Função criada', `"${payload.name}" foi salvo.`)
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
  role: RoleDto | null
  pending: boolean
  onClose: () => void
  onSave: (payload: CreateRolePayload | UpdateRolePayload) => void
}

function RoleFormModal({ role, pending, onClose, onSave }: FormProps) {
  const isEdit = !!role
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [color, setColor] = useState(DEFAULT_COLOR)
  const [icon, setIcon] = useState(DEFAULT_ICON)
  const [isActive, setIsActive] = useState(true)
  const [profile, setProfile] = useState('')

  useEffect(() => {
    if (role) {
      setName(role.name)
      setDescription(role.description ?? '')
      setColor(role.color || DEFAULT_COLOR)
      setIcon(role.icon || DEFAULT_ICON)
      setIsActive(role.isActive)
      setProfile(role.profile ?? '')
    }
  }, [role])

  const canSave = name.trim().length > 0

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!canSave) return
    const base = {
      name: name.trim(),
      description: description.trim() || null,
      color: color.trim() || null,
      icon: icon.trim() || null,
      profile: profile || null,
    }
    onSave(isEdit ? { ...base, isActive } : base)
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar função · ${role?.name}` : 'Nova função'}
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
              placeholder="Ex.: Desenvolvedor"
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
              placeholder="O que esta função representa…"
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
                  aria-label="Cor da função"
                />
                <PoInput
                  className="form-input mono"
                  value={color}
                  onChange={(e) => setColor(e.target.value)}
                  placeholder="#0c9abe"
                />
              </div>
            </div>
            <div className="u-col u-gap-4">
              <label className="form-label">Ícone (Font Awesome)</label>
              <PoInput
                className="form-input mono"
                value={icon}
                onChange={(e) => setIcon(e.target.value)}
                placeholder="fa-user-tie"
              />
            </div>
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Perfil de acesso (RBAC)</label>
            <PoSelect className="form-input" value={profile} onChange={(e) => setProfile(e.target.value)}>
              {PROFILE_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>{o.label}</option>
              ))}
            </PoSelect>
            <small className="muted u-fs-12">
              Define o que os usuários desta função enxergam no Portal. Sem perfil, eles
              ficam restritos ao Painel e à Configuração Pessoal (padrão negar).
            </small>
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Pré-visualização</label>
            <div><RoleChip name={name || 'Função'} color={color} icon={icon} /></div>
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
