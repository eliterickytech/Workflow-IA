import { PoBreadcrumb, PoButton, PoSelect, PoInput, PoTextarea, PoCheckbox } from '../../components/po/Controls'
import { KpiCard } from '../../components/widgets/Widgets'
import { useEffect, useMemo, useState } from 'react'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import {
  useCreateSquad,
  useDeleteSquad,
  useSquads,
  useUpdateSquad,
} from '../../hooks/useSquads'
import type { CreateSquadPayload } from '../../hooks/useSquads'
import { useActivities, useMyProjects } from '../../hooks/useActivities'
import { useAppConfig } from '../../hooks/useAppConfig'
import { useProjects } from '../../hooks/useProjects'
import { useUsers } from '../../hooks/useUsers'
import { apiErrorMessage } from '../../lib/api'
import { useAuth } from '../../lib/auth'
import { isRestricted } from '../../lib/rbac'
import type { SquadDto, UserDto } from '../../types/api'

// Permite CSS custom properties (--x) em inline styles.
type CSSVars = React.CSSProperties & Record<`--${string}`, string | number>

// Paleta de destaque (cor por equipe + por avatar), no espirito do mock.
const PALETTE = ['#0c9abe', '#7c5cff', '#e0699f', '#f0a63a', '#2bb673', '#e5604d', '#4a9df0', '#9b59b6']

function hashIdx(seed: string, mod: number) {
  let h = 0
  for (let i = 0; i < seed.length; i++) h = (h * 31 + seed.charCodeAt(i)) >>> 0
  return h % mod
}
function colorFor(seed: string) {
  return PALETTE[hashIdx(seed, PALETTE.length)]
}
function initials(name: string) {
  const parts = (name || '').trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase()
  return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase()
}

// Filtro de projeto: todos, um projeto (id) ou as equipes globais (sem projeto).
const ALL_PROJECTS = '__all__'
const GLOBAL_SQUADS = '__global__'

// Cor da assertividade por faixa: >=80% verde, 50-79.9% amarelo, <50% vermelho.
function assertColor(pct: number): string {
  if (pct >= 80) return 'var(--st-done)'
  if (pct >= 50) return 'var(--st-retry)'
  return 'var(--st-failed)'
}

export function SquadsPage() {
  const { user, isAdmin, isGlobalAdmin } = useAuth()
  const { data: squads, isFetching, isLoading } = useSquads()
  const { data: allProjects } = useProjects()
  const { data: myProjects } = useMyProjects()
  const { data: appConfig } = useAppConfig()
  const { data: usersPage } = useUsers({ pageSize: 500 })
  const { data: activitiesPage } = useActivities({ pageSize: 500 })
  const users = useMemo(() => usersPage?.items ?? [], [usersPage])
  const activities = useMemo(() => activitiesPage?.items ?? [], [activitiesPage])

  // RIC-184 (regra dura da RIC-181): perfil restrito sem squad nao ve dado nenhum —
  // a tela da lugar ao aviso (o backend ja devolve tudo vazio).
  const restrictedWithoutSquad = isRestricted(user) && (user?.squads?.length ?? 0) === 0

  const create = useCreateSquad()
  const update = useUpdateSquad()
  const del = useDeleteSquad()
  const confirm = useConfirm()
  const toast = useToast()

  const [editing, setEditing] = useState<SquadDto | null | undefined>(undefined)
  const [search, setSearch] = useState('')
  const [projectFilter, setProjectFilter] = useState(ALL_PROJECTS)
  const isModalOpen = editing !== undefined

  // Nome do projeto por id: catalogo de projetos + vinculos do usuario (quem nao lista o
  // catalogo ainda resolve os projetos aos quais tem acesso).
  const projectNameById = useMemo(() => {
    const map = new Map<string, string>()
    for (const p of myProjects ?? []) map.set(p.projectId.toLowerCase(), p.projectName)
    for (const p of allProjects ?? []) map.set(p.id.toLowerCase(), p.name)
    return map
  }, [allProjects, myProjects])
  const projectLabel = (projectId?: string | null) =>
    projectId ? projectNameById.get(projectId.toLowerCase()) ?? 'Projeto' : 'Global (todos os projetos)'

  // Opcoes do filtro: so os projetos que tem alguma equipe.
  const projectFilterOptions = useMemo(() => {
    const ids = new Map<string, string>()
    let hasGlobal = false
    for (const s of squads ?? []) {
      if (s.projectId) ids.set(s.projectId.toLowerCase(), projectNameById.get(s.projectId.toLowerCase()) ?? 'Projeto')
      else hasGlobal = true
    }
    const projects = [...ids.entries()]
      .map(([id, name]) => ({ id, name }))
      .sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'))
    return { projects, hasGlobal }
  }, [squads, projectNameById])

  // Membros por equipe (join: users[].squads[] referencia squad.id).
  const membersBySquad = useMemo(() => {
    const map = new Map<string, UserDto[]>()
    for (const u of users) {
      for (const sr of u.squads) {
        const arr = map.get(sr.id) ?? []
        arr.push(u)
        map.set(sr.id, arr)
      }
    }
    return map
  }, [users])

  // Atividades por equipe (vinculo direto activities.squadId -> squads._id).
  // projects = projetos distintos em que a equipe atua (activities.projectId).
  const activitiesBySquad = useMemo(() => {
    const map = new Map<string, { total: number; done: number; projects: Set<string> }>()
    for (const a of activities) {
      const key = (a.squadId ?? '').toLowerCase()
      if (!key) continue
      const agg = map.get(key) ?? { total: 0, done: 0, projects: new Set<string>() }
      agg.total++
      if (a.lastExecutionStatus === 'Completed') agg.done++
      if (a.projectId) agg.projects.add(a.projectId.toLowerCase())
      map.set(key, agg)
    }
    return map
  }, [activities])

  const kpi = useMemo(() => {
    const all = squads ?? []
    const now = new Date()
    // Atividades criadas no mes corrente (throughput do mes).
    const atividadesMes = activities.filter((a) => {
      const d = new Date(a.createdAt)
      return d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth()
    }).length
    // Adocao media: % de atividades vinculadas a equipe com ultima execucao Completed.
    const withSquad = activities.filter((a) => a.squadId)
    const done = withSquad.filter((a) => a.lastExecutionStatus === 'Completed').length
    const adocao = withSquad.length ? Math.round((done / withSquad.length) * 100) : null
    return {
      total: all.length,
      ativos: all.filter((s) => s.isActive).length,
      pessoas: new Set(users.filter((u) => u.squads.length > 0).map((u) => u.id)).size,
      atividadesMes,
      adocao,
    }
  }, [squads, users, activities])

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase()
    const all = (squads ?? []).filter((s) =>
      projectFilter === ALL_PROJECTS
        ? true
        : projectFilter === GLOBAL_SQUADS
          ? !s.projectId
          : (s.projectId ?? '').toLowerCase() === projectFilter)
    if (!q) return all
    return all.filter(
      (s) =>
        s.name.toLowerCase().includes(q) ||
        (s.description ?? '').toLowerCase().includes(q) ||
        s.slug.toLowerCase().includes(q),
    )
  }, [squads, search, projectFilter])

  const onDelete = async (s: SquadDto) => {
    const ok = await confirm({
      title: 'Desativar equipe?',
      message: <>A equipe <b>{s.name}</b> será desativada. Deseja continuar?</>,
      confirmLabel: 'Desativar',
      cancelLabel: 'Cancelar',
      tone: 'danger',
    })
    if (!ok) return
    try {
      await del.mutateAsync(s.id)
      toast.success('Equipe desativada', `"${s.name}" não está mais disponível.`)
    } catch {
      toast.error('Falha ao desativar', 'Tente novamente em instantes.')
    }
  }

  if (restrictedWithoutSquad) {
    return (
      <div>
        <div className="page-head">
          <PoBreadcrumb className="crumb">
            <li>Usuários</li>
            <li>Equipes</li>
          </PoBreadcrumb>
          <div className="page-head-row">
            <h1 className="page-h1">Equipes</h1>
          </div>
        </div>
        <div className="panel">
          <div className="panel-body">
            <div className="state-block">
              <i className="fa-solid fa-people-group"></i>
              <b>Você ainda não está vinculado a uma equipe</b>
              <span>
                Esta tela mostra a sua squad. Peça a um administrador para incluir você em uma equipe.
              </span>
            </div>
          </div>
        </div>
      </div>
    )
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Usuários</li>
          <li>Equipes</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Equipes</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {isFetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;atualizando…</>
                : <>{kpi.total} equipe{kpi.total !== 1 ? 's' : ''}</>}
            </div>
            {isAdmin && (
              <PoButton className="btn-mini brand" onClick={() => setEditing(null)}>
                <i className="fa-solid fa-plus"></i> Nova equipe
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="squad-toolbar">
        {(projectFilterOptions.projects.length > 1 || projectFilterOptions.hasGlobal) && (
          <PoSelect
            className="crud-select"
            value={projectFilter}
            onChange={(e) => setProjectFilter(e.target.value)}
            aria-label="Filtrar por projeto"
            data-cy="squads-project-filter"
          >
            <option value={ALL_PROJECTS}>Todos os projetos</option>
            {projectFilterOptions.projects.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
            {projectFilterOptions.hasGlobal && <option value={GLOBAL_SQUADS}>Globais (sem projeto)</option>}
          </PoSelect>
        )}
        <div className="squad-search">
          <i className="fa-solid fa-magnifying-glass"></i>
          <PoInput
            className="form-input"
            placeholder="Buscar equipe…"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-users-rectangle">
          <div className="stat-kicker">Equipes ativas</div>
          <div className="stat-value">{kpi.ativos}</div>
        </KpiCard>
        <KpiCard icon="fa-user-group">
          <div className="stat-kicker">Pessoas</div>
          <div className="stat-value">{kpi.pessoas}</div>
        </KpiCard>
        <KpiCard icon="fa-list-check">
          <div className="stat-kicker">Atividades · mês</div>
          <div className="stat-value">{kpi.atividadesMes}</div>
        </KpiCard>
        <KpiCard icon="fa-arrow-trend-up">
          <div className="stat-kicker">Adoção média</div>
          <div className="stat-value">{kpi.adocao === null ? '—' : `${kpi.adocao}%`}</div>
        </KpiCard>
      </div>

      {isLoading && <div className="u-empty-cell">Carregando…</div>}
      {!isLoading && filtered.length === 0 && (
        <div className="u-empty-cell">
          {search || projectFilter !== ALL_PROJECTS ? 'Nenhuma equipe encontrada.' : 'Nenhuma equipe cadastrada.'}
        </div>
      )}

      {filtered.length > 0 && (
        <div className="squad-grid">
          {filtered.map((s) => {
            const members = membersBySquad.get(s.id) ?? []
            const squadAgg = activitiesBySquad.get(s.id.toLowerCase()) ?? { total: 0, done: 0, projects: new Set<string>() }
            const acts = squadAgg.total
            const assertividade = acts ? Math.round((squadAgg.done / acts) * 100) : null
            const projetos = squadAgg.projects.size
            const shown = members.slice(0, 5)
            const extra = members.length - shown.length
            return (
              <div
                key={s.id}
                className={`squad-card${s.isActive ? '' : ' inactive'}`}
                style={{ '--sc': colorFor(s.id) } as CSSVars}
              >
                <div className="squad-card-head">
                  <span className="squad-badge"><i className="fa-solid fa-users"></i></span>
                  <div className="squad-card-meta">
                    <b>{s.name}</b>
                    <small>{s.description || s.slug}</small>
                    <small title="Projeto da equipe" data-cy="squad-card-project">
                      <i className={`fa-solid ${s.projectId ? 'fa-folder' : 'fa-globe'}`}></i> {projectLabel(s.projectId)}
                    </small>
                  </div>
                  {isAdmin && (
                    <div className="squad-card-actions">
                      <PoButton className="squad-edit" title="Editar" onClick={() => setEditing(s)}>
                        <i className="fa-solid fa-pen"></i>
                      </PoButton>
                      <PoButton className="squad-edit" title="Desativar" onClick={() => void onDelete(s)}>
                        <i className="fa-solid fa-trash"></i>
                      </PoButton>
                    </div>
                  )}
                </div>

                <div className="squad-members">
                  <span className="squad-members-label">
                    {members.length} membro{members.length !== 1 ? 's' : ''}
                  </span>
                  <div className="squad-avatars">
                    {shown.map((m) => (
                      <span
                        key={m.id}
                        className="squad-av"
                        style={{ '--av': colorFor(m.id) } as CSSVars}
                        title={m.displayName}
                      >
                        {initials(m.displayName)}
                      </span>
                    ))}
                    {extra > 0 && <span className="squad-av more">+{extra}</span>}
                  </div>
                </div>

                <div className="squad-card-foot">
                  <div className="squad-stat"><b>{acts}</b><small>Atividades</small></div>
                  <div className="squad-stat">
                    <b style={assertividade === null ? undefined : { color: assertColor(assertividade) }}>
                      {assertividade === null ? '—' : `${assertividade}%`}
                    </b>
                    <small>Assertividade</small>
                  </div>
                  <div className="squad-stat"><b>{projetos}</b><small>Projetos</small></div>
                </div>
              </div>
            )
          })}
        </div>
      )}

      {isModalOpen && (
        <SquadFormModal
          squad={editing}
          isGlobalAdmin={isGlobalAdmin}
          projects={(allProjects ?? []).filter((p) => p.isActive || p.id.toLowerCase() === editing?.projectId?.toLowerCase())}
          activeProjectName={appConfig?.projectName ?? null}
          projectLabel={projectLabel}
          onClose={() => setEditing(undefined)}
          onSave={async (payload) => {
            const isEdit = !!editing
            try {
              if (editing) await update.mutateAsync({ id: editing.id, payload })
              else await create.mutateAsync(payload)
              setEditing(undefined)
              toast.success(isEdit ? 'Equipe atualizada' : 'Equipe criada', `"${payload.name}" foi salvo.`)
            } catch (err) {
              toast.error('Falha ao salvar', apiErrorMessage(err, 'Verifique os dados e tente novamente.'))
            }
          }}
          pending={create.isPending || update.isPending}
        />
      )}
    </div>
  )
}

interface FormProps {
  squad: SquadDto | null
  pending: boolean
  /** So o Administrador Global escolhe o projeto (e a equipe global); o admin de projeto
   *  cria no projeto ativo e nao move a equipe de projeto (regra do backend). */
  isGlobalAdmin: boolean
  projects: { id: string; name: string }[]
  activeProjectName: string | null
  projectLabel: (projectId?: string | null) => string
  onClose: () => void
  onSave: (payload: CreateSquadPayload & { isActive?: boolean }) => void
}

// Valor do seletor que mantem o padrao do backend (projeto ativo da sessao na criacao).
const ACTIVE_PROJECT = '__active__'

function SquadFormModal({ squad, pending, isGlobalAdmin, projects, activeProjectName, projectLabel, onClose, onSave }: FormProps) {
  const isEdit = !!squad
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [isActive, setIsActive] = useState(true)
  // '' = global; id = projeto; ACTIVE_PROJECT = padrao da criacao (projeto ativo).
  const [projectId, setProjectId] = useState<string>(ACTIVE_PROJECT)

  useEffect(() => {
    if (squad) {
      setName(squad.name)
      setDescription(squad.description ?? '')
      setIsActive(squad.isActive)
      setProjectId(squad.projectId ?? '')
    }
  }, [squad])

  // Na criacao, o padrao aparece como o projeto ativo quando ele esta no catalogo.
  const activeMatch = activeProjectName ? projects.find((p) => p.name === activeProjectName) : undefined
  const selectedProject = projectId === ACTIVE_PROJECT && activeMatch ? activeMatch.id : projectId

  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!name.trim()) return
    const sendProject = isGlobalAdmin && selectedProject !== ACTIVE_PROJECT
    onSave({
      name: name.trim(),
      description: description.trim() || null,
      ...(sendProject ? { projectId: selectedProject } : {}),
      ...(isEdit ? { isActive } : {}),
    })
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-480" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-plus'}`}></i>{' '}
            {isEdit ? `Editar equipe · ${squad?.name}` : 'Nova equipe'}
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
              placeholder="Ex.: PeopleBudget Core"
              autoFocus
              required
            />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label">Descrição</label>
            <PoTextarea
              className="form-input"
              rows={3}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="O que esta equipe faz..."
            />
          </div>
          <div className="u-col u-gap-4">
            <label className="form-label" htmlFor="squad-project">Projeto</label>
            {isGlobalAdmin ? (
              <PoSelect
                id="squad-project"
                className="form-input"
                value={selectedProject}
                onChange={(e) => setProjectId(e.target.value)}
                data-cy="squad-form-project"
              >
                {selectedProject === ACTIVE_PROJECT && (
                  <option value={ACTIVE_PROJECT}>Projeto ativo{activeProjectName ? ` (${activeProjectName})` : ''}</option>
                )}
                {projects.map((p) => (
                  <option key={p.id} value={p.id}>{p.name}</option>
                ))}
                <option value="">Global (todos os projetos)</option>
              </PoSelect>
            ) : (
              <PoInput
                id="squad-project"
                className="form-input"
                value={isEdit ? projectLabel(squad?.projectId) : activeProjectName ?? 'Projeto ativo'}
                disabled
                title="Só o Administrador Global altera o projeto da equipe."
                data-cy="squad-form-project"
              />
            )}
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
          <PoButton type="submit" className="btn-mini brand" disabled={pending || !name.trim()}>
            {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando...</> : <><i className="fa-solid fa-check"></i> Salvar</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
