import { PoBreadcrumb, PoButton, PoSelect, PoInput } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useMemo, useState } from 'react'
import { KpiCard, Panel } from '../../components/widgets/Widgets'
import { TableSkeleton } from '../../components/widgets/Skeleton'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { avatarColor, initials, relTime } from '../../lib/userVisual'
import {
  useDeleteUser,
  useUsers,
  type UserFilters,
} from '../../hooks/useUsers'
import { useRoles } from '../../hooks/useRoles'
import { useAuth } from '../../lib/auth'
import type { UserDto } from '../../types/api'
import { UserFormModal } from './UserFormModal'

function fmtDate(iso: string | null | undefined) {
  if (!iso) return 'nunca'
  const d = new Date(iso)
  return d.toLocaleDateString('pt-BR') + ' ' + d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

function daysSince(iso: string | null | undefined): number | null {
  if (!iso) return null
  return Math.floor((Date.now() - new Date(iso).getTime()) / 86_400_000)
}

export function UsersPage() {
  const [search, setSearch] = useState('')
  const [role, setRole] = useState<string>('')
  const [isActiveStr, setIsActiveStr] = useState<string>('')
  const [inactiveDays, setInactiveDays] = useState<number>(0)
  const [page, setPage] = useState(1)
  const pageSize = 10

  const [editing, setEditing] = useState<UserDto | null | undefined>(undefined)
  const isModalOpen = editing !== undefined

  const filters: UserFilters = useMemo(() => {
    const f: UserFilters = { page, pageSize }
    if (search.trim()) f.search = search.trim()
    if (role) f.role = role
    if (isActiveStr === 'true') f.isActive = true
    else if (isActiveStr === 'false') f.isActive = false
    return f
  }, [search, role, isActiveStr, page])

  const { data, isLoading, isError, isFetching } = useUsers(filters)
  const { data: roles } = useRoles(true)
  const { isAdmin } = useAuth()
  const del = useDeleteUser()
  const confirm = useConfirm()
  const toast = useToast()

  const visible = useMemo(() => {
    const items = data?.items ?? []
    if (inactiveDays <= 0) return items
    return items.filter((u) => {
      const d = daysSince(u.lastLoginAt)
      return d === null || d >= inactiveDays
    })
  }, [data, inactiveDays])

  const kpis = useMemo(() => {
    const items = data?.items ?? []
    return {
      total: data?.total ?? items.length,
      admins: items.filter((u) => u.isAdministrator || u.isGlobalAdmin).length,
      ativos: items.filter((u) => u.isActive && !u.isPendingRelease).length,
      equipes: new Set(items.flatMap((u) => u.squads.map((s) => s.id))).size,
    }
  }, [data])

  const onDelete = async (u: UserDto) => {
    const ok = await confirm({
      title: 'Deletar usuário?',
      message: <>O usuário <b>{u.email}</b> será deletado. Esta ação não pode ser desfeita.</>,
      confirmLabel: 'Deletar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(u.id)
      toast.success('Usuário deletado', `"${u.email}" foi removido do sistema.`)
    } catch {
      toast.error('Falha ao deletar', 'Tente novamente em instantes.')
    }
  }
  const total = data?.total ?? 0
  const totalPages = data?.totalPages ?? 0

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Administração</li>
          <li>Usuários</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Usuários</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{total} registro{total !== 1 ? 's' : ''}</>
              }
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
                <i className="fa-solid fa-user-plus"></i> Novo usuário
              </PoButton>
            )}
          </div>
        </div>
      </div>

      {/* KPIs */}
      <div className="kpi-row act-summary">
        <KpiCard icon="fa-users" iconColor="var(--fg3)">
          <div className="stat-kicker">Total de usuários</div>
          <div className="stat-value">{kpis.total}</div>
        </KpiCard>
        <KpiCard icon="fa-user-shield" iconColor="var(--tt-primary)">
          <div className="stat-kicker">Administradores</div>
          <div className="stat-value u-t-primary">{kpis.admins}</div>
        </KpiCard>
        <KpiCard icon="fa-user-check" iconColor="var(--st-done)">
          <div className="stat-kicker">Ativos</div>
          <div className="stat-value u-t-done">{kpis.ativos}</div>
        </KpiCard>
        <KpiCard icon="fa-users-rectangle" iconColor="var(--fg3)">
          <div className="stat-kicker">Equipes distintas</div>
          <div className="stat-value">{kpis.equipes}</div>
        </KpiCard>
      </div>

      <Panel
        title="Usuários"
        sub={visible.length !== total ? `· filtrados ${visible.length} de ${total}` : `· ${total} registros`}
        actions={
          <div className="crud-filters">
            <PoSelect className="crud-select" value={role} onChange={(e) => { setRole(e.target.value); setPage(1) }}>
              <option value="">Todas as funções</option>
              {(roles ?? []).map((r) => (
                <option key={r.id} value={r.id}>{r.name}</option>
              ))}
            </PoSelect>
            <PoSelect className="crud-select" value={isActiveStr} onChange={(e) => { setIsActiveStr(e.target.value); setPage(1) }}>
              <option value="">Todas as situações</option>
              <option value="true">Ativos</option>
              <option value="false">Inativos</option>
            </PoSelect>
            <PoSelect className="crud-select" value={inactiveDays} onChange={(e) => setInactiveDays(Number(e.target.value) || 0)}>
              <option value={0}>Acesso: qualquer</option>
              <option value={7}>Sem acesso ≥ 7 dias</option>
              <option value={30}>Sem acesso ≥ 30 dias</option>
              <option value={90}>Sem acesso ≥ 90 dias</option>
            </PoSelect>
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                type="text"
                value={search}
                placeholder="Buscar nome ou email…"
                onChange={(e) => { setSearch(e.target.value); setPage(1) }}
              />
            </div>
          </div>
        }
      >
        {isLoading && (
          <TableSkeleton rows={pageSize} cols={['user', 'chip', 'text', 'short', 'short', 'actions']} />
        )}
        {isError && <div className="u-empty-cell u-t-failed">Falha ao carregar usuários.</div>}
        {!isLoading && !isError && visible.length === 0 && (
          <div className="u-empty-cell">Nenhum usuário encontrado com esses filtros.</div>
        )}

        {visible.length > 0 && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Usuário</th>
                  <th>Função</th>
                  <th>Equipe</th>
                  <th>Situação</th>
                  <th>Último acesso</th>
                  <th style={{ width: 140, textAlign: 'right' }}>Ações</th>
                </tr>
              </thead>
              <tbody>
                {visible.map((u) => (
                  <tr key={u.id} className={!u.isActive ? 'row-warn' : undefined}>
                    <td>
                      <div className="u-row u-items-center u-gap-10">
                        <span className="crud-av" style={{ background: avatarColor(u.email) }}>
                          {initials(u)}
                        </span>
                        <div className="u-col u-gap-2">
                          <span className="issue-link u-pointer" onClick={() => setEditing(u)}>
                            {u.displayName}
                          </span>
                          <small className="muted block u-fs-11">{u.email}</small>
                        </div>
                      </div>
                    </td>
                    <td>
                      {u.roles.length === 0
                        ? <span className="muted u-italic u-fs-12">—</span>
                        : u.roles.map((r) => (
                            <span key={r.id} className="chip soft u-fs-11" style={{ marginRight: 4 }}>
                              <i className={`fa-solid ${r.icon || 'fa-user-tag'}`} style={{ color: r.color || undefined }}></i> {r.name}
                            </span>
                          ))}
                    </td>
                    <td className="u-fs-12">
                      {u.squads.length === 0
                        ? <span className="muted u-italic">—</span>
                        : u.squads.map((s) => (
                            <span key={s.id} className="chip soft u-fs-11" style={{ marginRight: 4 }}>{s.name}</span>
                          ))}
                    </td>
                    <td>
                      {u.isPendingRelease
                        ? <span className="u-fs-12 u-t-primary">
                            <i className="fa-solid fa-hourglass-half u-fs-9"></i> Pendente
                          </span>
                        : u.isActive
                        ? <span className="u-fs-12 u-t-done">
                            <i className="fa-solid fa-circle u-fs-9"></i> Ativo
                          </span>
                        : <span className="u-fs-12 u-t-failed">
                            <i className="fa-solid fa-circle u-fs-9"></i> Inativo
                          </span>
                      }
                    </td>
                    <td className="muted u-fs-12">
                      <span title={fmtDate(u.lastLoginAt)}>{relTime(u.lastLoginAt)}</span>
                    </td>
                    <td className="ta-r">
                      <PoActions className="row-actions u-justify-end">
                        {u.isPendingRelease ? (
                          <PoButton
                            className="btn-mini ghost xs u-t-primary"
                            title="Analisar solicitação de acesso"
                            onClick={() => setEditing(u)}
                          >
                            <i className="fa-solid fa-user-clock"></i>
                          </PoButton>
                        ) : (
                          <PoButton className="btn-mini ghost xs" title="Editar" onClick={() => setEditing(u)}>
                            <i className="fa-solid fa-pen"></i>
                          </PoButton>
                        )}
                        {isAdmin && (
                          <PoButton className="btn-mini ghost xs u-t-failed" title="Excluir" onClick={() => void onDelete(u)}>
                            <i className="fa-solid fa-trash"></i>
                          </PoButton>
                        )}
                      </PoActions>
                    </td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        )}

        {totalPages > 1 && (
          <div className="crud-pager">
            <span className="muted u-fs-12">Página {page} de {totalPages}</span>
            <div className="pager-ctrls u-row u-gap-6">
              <PoButton className="btn-mini ghost xs" disabled={page <= 1} onClick={() => setPage((p) => Math.max(1, p - 1))}>
                <i className="fa-solid fa-chevron-left"></i> Anterior
              </PoButton>
              <PoButton className="btn-mini ghost xs" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                Próximo <i className="fa-solid fa-chevron-right"></i>
              </PoButton>
            </div>
          </div>
        )}
      </Panel>

      {isModalOpen && (
        <UserFormModal user={editing} onClose={() => setEditing(undefined)} />
      )}
    </div>
  )
}
