import { PoButton, PoInput } from '../../components/po/Controls'
import { useEffect, useState } from 'react'
import { useToast } from '../../components/feedback/Feedback'
import {
  useAdminResetPassword,
  useChangeMyPassword,
  useCreateUser,
  useUpdateUser,
  type UpdateUserPayload,
} from '../../hooks/useUsers'
import { useRoles } from '../../hooks/useRoles'
import { useSquads } from '../../hooks/useSquads'
import { useLlmProviders } from '../../hooks/useLlmProviders'
import { useProjects } from '../../hooks/useProjects'
import { useAuth } from '../../lib/auth'
import type { UserDto } from '../../types/api'
import {
  MIXED_PROJECTS_MESSAGE,
  isSquadBlocked,
  lockedProjectId,
  selectedSquadProjects,
  squadLabel,
} from './userSquadProject'

interface Props {
  user?: UserDto | null
  onClose: () => void
}

function toggleId(list: string[], id: string): string[] {
  return list.includes(id) ? list.filter((x) => x !== id) : [...list, id]
}

/**
 * Modal de criar/editar usuário. Permissão por perfil:
 *  - Admin: edita tudo (própria conta e de outros) + redefinir senha.
 *  - Não-admin: campos de perfil DESABILITADOS. Na PRÓPRIA conta só pode trocar
 *    a senha (exige a senha atual); em OUTRA conta é somente leitura.
 * Criação (POST) é restrita a admin.
 */
export function UserFormModal({ user, onClose }: Props) {
  const isEdit = !!user
  const toast = useToast()
  const create = useCreateUser()
  const update = useUpdateUser()
  const { user: currentUser, isAdmin } = useAuth()
  const { data: roles } = useRoles(true)
  const { data: squads } = useSquads(true)
  const { data: llmCatalog } = useLlmProviders()
  const { data: projects } = useProjects()

  const isOwnAccount = !!user && !!currentUser && user.id === currentUser.id
  // Somente admin edita perfil (nome/funções/equipes/ativo/liberar). Não-admin
  // vê os campos desabilitados; na própria conta pode apenas trocar a senha.
  const canEdit = isAdmin

  const [email, setEmail] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [roleIds, setRoleIds] = useState<string[]>([])
  const [squadIds, setSquadIds] = useState<string[]>([])
  // LLMs liberadas ao usuario pelo admin + a default obrigatoria (RIC-149).
  const [llmIds, setLlmIds] = useState<string[]>([])
  const [defaultLlmId, setDefaultLlmId] = useState<string | null>(null)
  const [isActive, setIsActive] = useState(true)
  // "Liberado" = inverso de isPendingRelease. Off enquanto pendente de liberação;
  // ao ligar e salvar, dispara o e-mail de definição de senha.
  const [liberado, setLiberado] = useState(false)
  const [err, setErr] = useState<string | null>(null)

  // O vinculo do usuario e gravado no projeto das equipes: na criacao o projeto sai das equipes
  // escolhidas; na edicao fica o do cadastro, e equipes de outro projeto ficam bloqueadas.
  const locked = lockedProjectId(isEdit ? user?.projectId : null, squadIds, squads)
  const lockedName = locked ? projects?.find((p) => p.id === locked)?.name ?? 'Projeto desconhecido' : null
  const sortedSquads = [...(squads ?? [])].sort((a, b) =>
    squadLabel(a, projects).localeCompare(squadLabel(b, projects), 'pt-BR'))

  useEffect(() => {
    if (user) {
      setEmail(user.email)
      setDisplayName(user.displayName)
      setRoleIds(user.roles.map((r) => r.id))
      setSquadIds(user.squads.map((s) => s.id))
      setLlmIds([...new Set(user.llmProviderIds ?? [])])
      setDefaultLlmId(user.defaultLlmProviderId ?? null)
      setIsActive(user.isActive)
      setLiberado(!user.isPendingRelease)
    }
  }, [user])

  // Liberar/remover uma LLM ao usuario. Ao liberar sem default, marca a primeira
  // como default; ao remover a default, promove a proxima liberada (ou nenhuma).
  const toggleLlm = (id: string) => {
    if (!canEdit) return
    const has = llmIds.includes(id)
    const next = has ? llmIds.filter((x) => x !== id) : [...llmIds, id]
    setLlmIds(next)
    if (has) {
      if (defaultLlmId === id) setDefaultLlmId(next[0] ?? null)
    } else if (!defaultLlmId) {
      setDefaultLlmId(id)
    }
  }

  const submit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErr(null)
    if (!canEdit) return // não-admin não salva perfil (só a própria senha, em seção separada)
    // RIC-183 (regra dura): toda pessoa deve pertencer a pelo menos uma squad — sem
    // squad, o perfil restrito não enxerga dado nenhum. O backend também valida.
    if (squadIds.length === 0) {
      setErr('Selecione pelo menos uma equipe (squad) — toda pessoa deve pertencer a uma squad.')
      return
    }
    if (selectedSquadProjects(squadIds, squads).length > 1) {
      setErr(MIXED_PROJECTS_MESSAGE)
      return
    }
    try {
      if (isEdit && user) {
        if (llmIds.length > 0 && !defaultLlmId) {
          setErr('Marque a LLM padrao entre as liberadas.')
          return
        }
        const payload: UpdateUserPayload = {
          displayName: displayName.trim(),
          isActive,
          roleIds,
          squadIds,
          llmProviderIds: llmIds,
          defaultLlmProviderId: defaultLlmId,
        }
        // Só envia isPendingRelease quando o "Liberado" muda o estado atual (o
        // backend só dispara o e-mail na transição true -> false).
        const newPending = !liberado
        if (user.isPendingRelease !== newPending) payload.isPendingRelease = newPending
        await update.mutateAsync({ id: user.id, payload })
        toast.success('Usuário atualizado', `Os dados de "${user.email}" foram salvos.`)
      } else {
        if (!email.trim() || !displayName.trim()) {
          setErr('Email e nome são obrigatórios.')
          return
        }
        await create.mutateAsync({
          email: email.trim(),
          displayName: displayName.trim(),
          roleIds,
          squadIds,
        })
        toast.success('Usuário criado', `"${email.trim()}" nasceu pendente de liberação.`)
      }
      onClose()
    } catch (ex: unknown) {
      const e = ex as { response?: { data?: { message?: string } } }
      toast.error('Falha ao salvar usuário', e.response?.data?.message ?? 'Tente novamente em instantes.')
    }
  }

  const pending = create.isPending || update.isPending

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal w-620" onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className={`fa-solid ${isEdit ? 'fa-pen' : 'fa-user-plus'}`}></i>{' '}
            {isEdit ? `Editar usuário · ${user?.email}` : 'Novo usuário'}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">
          {isEdit && !canEdit && (
            <div className="modal-warn u-fs-12">
              <i className="fa-solid fa-lock u-mr-6"></i>
              {isOwnAccount
                ? 'Você só pode alterar a sua senha. Os demais dados são gerenciados por um administrador.'
                : 'Somente leitura — apenas administradores podem editar usuários.'}
            </div>
          )}

          {!isEdit && (
            <div className="u-col u-gap-4">
              <label className="form-label">Email</label>
              <PoInput
                type="email"
                className="form-input"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="usuário@hr-peoplebudget.local"
                autoFocus
                required
              />
            </div>
          )}

          <div className="u-col u-gap-4">
            <label className="form-label">Nome de exibição</label>
            <PoInput
              type="text"
              className="form-input"
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              disabled={!canEdit}
              required
            />
          </div>

          {!isEdit && (
            <span className="form-hint">
              <i className="fa-solid fa-circle-info u-mr-6"></i>
              O usuário nasce pendente de liberação. Ao ser liberado, ele recebe um
              e-mail para definir a própria senha.
            </span>
          )}

          <div className="u-col u-gap-4">
            <label className="form-label">Funções</label>
            <div className="u-row u-gap-6 u-wrap">
              {(roles ?? []).map((r) => {
                const on = roleIds.includes(r.id)
                return (
                  <PoButton
                    type="button"
                    key={r.id}
                    className={`chip soft u-fs-12${canEdit ? ' u-pointer' : ''}`}
                    style={{ opacity: on ? 1 : 0.45 }}
                    disabled={!canEdit}
                    onClick={() => canEdit && setRoleIds((cur) => toggleId(cur, r.id))}
                  >
                    <i className={`fa-solid ${r.icon || 'fa-user-tag'}`} style={{ color: r.color || undefined }}></i> {r.name}
                    {on && <i className="fa-solid fa-check u-ml-6"></i>}
                  </PoButton>
                )
              })}
              {(roles ?? []).length === 0 && (
                <span className="muted u-fs-12 u-italic">Nenhuma função cadastrada (cadastre em Funções).</span>
              )}
            </div>
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Equipes</label>
            <div className="u-row u-gap-6 u-wrap">
              {sortedSquads.map((s) => {
                const on = squadIds.includes(s.id)
                const blocked = isSquadBlocked(s, locked, on)
                return (
                  <PoButton
                    type="button"
                    key={s.id}
                    className={`chip soft u-fs-12${canEdit && !blocked ? ' u-pointer' : ''}`}
                    style={{ opacity: on ? 1 : blocked ? 0.25 : 0.45 }}
                    disabled={!canEdit || blocked}
                    title={blocked ? `Equipe de outro projeto: o usuário fica em ${lockedName}.` : undefined}
                    onClick={() => canEdit && !blocked && setSquadIds((cur) => toggleId(cur, s.id))}
                  >
                    <i className="fa-solid fa-users"></i> {squadLabel(s, projects)}
                    {on && <i className="fa-solid fa-check u-ml-6"></i>}
                  </PoButton>
                )
              })}
              {(squads ?? []).length === 0 && (
                <span className="muted u-fs-12 u-italic">Nenhuma equipe cadastrada (cadastre em Equipes).</span>
              )}
            </div>
            <span className="form-hint" data-testid="user-project-hint">
              <i className="fa-solid fa-diagram-project u-mr-6"></i>
              {isEdit
                ? <>Projeto do cadastro: <b>{lockedName ?? '—'}</b>. Só equipes deste projeto (ou globais); para outro projeto, cadastre o mesmo e-mail com a equipe de lá.</>
                : lockedName
                  ? <>Projeto do usuário: <b>{lockedName}</b> (definido pelas equipes escolhidas).</>
                  : <>O projeto do usuário é o das equipes escolhidas. Equipes de projetos diferentes não podem ser misturadas.</>}
            </span>
          </div>

          {isEdit && (
            <div className="u-col u-gap-4">
              <label className="form-label">LLMs do usuário</label>
              <div className="u-row u-gap-6 u-wrap">
                {(llmCatalog ?? []).map((p) => {
                  const on = llmIds.includes(p.id)
                  return (
                    <PoButton
                      type="button"
                      key={p.id}
                      className={`chip soft u-fs-12${canEdit ? ' u-pointer' : ''}`}
                      style={{ opacity: on ? 1 : 0.45 }}
                      disabled={!canEdit}
                      onClick={() => toggleLlm(p.id)}
                    >
                      <i className="fa-solid fa-microchip" style={{ color: p.color || undefined }}></i> {p.displayName}
                      {on && <i className="fa-solid fa-check u-ml-6"></i>}
                    </PoButton>
                  )
                })}
                {(llmCatalog ?? []).length === 0 && (
                  <span className="muted u-fs-12 u-italic">Nenhuma LLM cadastrada no catálogo.</span>
                )}
              </div>

              {llmIds.length > 0 && (
                <div className="u-col u-gap-4">
                  <label className="form-label">LLM padrão (obrigatória)</label>
                  <div className="u-row u-gap-6 u-wrap">
                    {llmIds.map((id) => {
                      const p = (llmCatalog ?? []).find((x) => x.id === id)
                      if (!p) return null
                      const isDef = defaultLlmId === id
                      return (
                        <PoButton
                          type="button"
                          key={id}
                          className={`chip soft u-fs-12${canEdit ? ' u-pointer' : ''}`}
                          style={{ opacity: isDef ? 1 : 0.45 }}
                          disabled={!canEdit}
                          onClick={() => canEdit && setDefaultLlmId(id)}
                        >
                          <i className="fa-solid fa-star" style={{ color: isDef ? 'var(--orange)' : undefined }}></i> {p.displayName}
                        </PoButton>
                      )
                    })}
                  </div>
                </div>
              )}

              <span className="form-hint">
                <i className="fa-solid fa-circle-info u-mr-6"></i>
                Libere as LLMs do usuário e marque a padrão (obrigatória). Só o admin edita; o usuário autentica a CLI depois.
              </span>
            </div>
          )}

          {isEdit && (
            <div
              className="set-toggle"
              onClick={canEdit ? () => setIsActive((v) => !v) : undefined}
              style={{ cursor: canEdit ? 'pointer' : 'default', opacity: canEdit ? 1 : 0.7 }}
            >
              <div>
                <b>Ativo</b>
                <small>Porteiro de acesso: desative para bloquear o login sem excluir o usuário.</small>
              </div>
              <div className={`switch${isActive ? ' on' : ''}`}>
                <span className="knob"></span>
              </div>
            </div>
          )}

          {isEdit && (
            <div className="u-col u-gap-6">
              <div
                className="set-toggle"
                onClick={canEdit && user?.isPendingRelease ? () => setLiberado((v) => !v) : undefined}
                style={{
                  cursor: canEdit && user?.isPendingRelease ? 'pointer' : 'default',
                  opacity: canEdit && user?.isPendingRelease ? 1 : 0.7,
                }}
              >
                <div>
                  <b>Liberar acesso</b>
                  <small>Ao liberar e salvar, enviamos um e-mail para o usuário definir a senha.</small>
                </div>
                <div className={`switch${liberado ? ' on' : ''}`}>
                  <span className="knob"></span>
                </div>
              </div>
              {user?.isPendingRelease ? (
                <span className="form-hint">
                  <i className="fa-solid fa-hourglass-half u-mr-6"></i>
                  Pendente de liberação: ao liberar e salvar, o usuário recebe o e-mail para definir a senha.
                </span>
              ) : (
                <span className="form-hint u-t-done">
                  <i className="fa-solid fa-circle-check u-mr-6"></i>
                  Acesso já liberado.
                </span>
              )}
            </div>
          )}

          {/* Senha: admin redefine QUALQUER usuário (a própria conta e a de outros);
              não-admin só troca a PRÓPRIA (exige a senha atual). */}
          {isEdit && user && isAdmin && <AdminResetPasswordSection userId={user.id} />}
          {isEdit && user && !isAdmin && isOwnAccount && <SelfChangePasswordSection userId={user.id} />}

          {err && <div className="modal-warn u-fs-12">{err}</div>}
        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={pending}>
            {canEdit ? 'Cancelar' : 'Fechar'}
          </PoButton>
          {canEdit && (
            <PoButton type="submit" className="btn-mini brand" disabled={pending}>
              {pending ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</> : <><i className="fa-solid fa-check"></i> Salvar</>}
            </PoButton>
          )}
        </div>
      </form>
    </div>
  )
}

/**
 * Seção embutida do modal de usuário: redefinição administrativa de senha
 * (POST /api/users/{id}/password/admin-reset — não exige a senha atual).
 * Substitui o antigo prompt() nativo pelo padrão de formulário do sistema.
 */
function AdminResetPasswordSection({ userId }: { userId: string }) {
  const toast = useToast()
  const reset = useAdminResetPassword()
  const [pwd, setPwd] = useState('')
  const [show, setShow] = useState(false)
  const [msg, setMsg] = useState<string | null>(null)

  const handleReset = async () => {
    setMsg(null)
    if (pwd.length < 8) {
      setMsg('A senha deve ter no mínimo 8 caracteres.')
      return
    }
    try {
      await reset.mutateAsync({ id: userId, newPassword: pwd })
      setPwd('')
      toast.success('Senha redefinida', 'O usuário já pode entrar com a nova senha.')
    } catch (ex: unknown) {
      const e = ex as { response?: { data?: { message?: string } } }
      toast.error('Falha ao redefinir a senha', e.response?.data?.message ?? 'Tente novamente em instantes.')
    }
  }

  return (
    <div className="u-col u-gap-6">
      <label className="form-label">Redefinir senha</label>
      <div className="u-row u-gap-6 u-wrap u-items-center">
        <PoInput
          type={show ? 'text' : 'password'}
          className="form-input"
          style={{ flex: '1 1 200px', minWidth: 0 }}
          placeholder="Nova senha (mín. 8 caracteres)"
          value={pwd}
          autoComplete="new-password"
          onChange={(e) => { setPwd(e.target.value); setMsg(null) }}
          onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); handleReset() } }}
        />
        <PoButton
          type="button"
          className="btn-mini ghost"
          title={show ? 'Ocultar' : 'Mostrar'}
          onClick={() => setShow((s) => !s)}
        >
          <i className={`fa-solid ${show ? 'fa-eye-slash' : 'fa-eye'}`}></i>
        </PoButton>
        <PoButton
          type="button"
          className="btn-mini brand"
          onClick={handleReset}
          disabled={reset.isPending || pwd.length < 8}
        >
          {reset.isPending
            ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Redefinindo…</>
            : <><i className="fa-solid fa-key"></i> Redefinir</>}
        </PoButton>
      </div>
      {msg && (
        <span className="form-hint u-t-failed">
          <i className="fa-solid fa-triangle-exclamation u-mr-6"></i>
          {msg}
        </span>
      )}
      {!msg && <span className="form-hint">Redefinição administrativa — não exige a senha atual.</span>}
    </div>
  )
}

/**
 * Seção embutida: troca da PRÓPRIA senha (self-service, exige a senha atual).
 * Usa PUT /api/users/{id}/password — o único endpoint de senha que um não-admin
 * pode chamar, e apenas para o próprio id.
 */
function SelfChangePasswordSection({ userId }: { userId: string }) {
  const toast = useToast()
  const change = useChangeMyPassword()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [confirm, setConfirm] = useState('')
  const [show, setShow] = useState(false)
  const [msg, setMsg] = useState<string | null>(null)

  const handleChange = async () => {
    setMsg(null)
    if (next.length < 8) {
      setMsg('A nova senha deve ter no mínimo 8 caracteres.')
      return
    }
    if (next !== confirm) {
      setMsg('A confirmação não confere com a nova senha.')
      return
    }
    try {
      await change.mutateAsync({ id: userId, currentPassword: current, newPassword: next })
      setCurrent('')
      setNext('')
      setConfirm('')
      toast.success('Senha alterada', 'Sua nova senha já está valendo.')
    } catch (ex: unknown) {
      const e = ex as { response?: { data?: { message?: string }; status?: number } }
      const text =
        e.response?.status === 401
          ? 'Senha atual incorreta.'
          : e.response?.data?.message ?? 'Tente novamente em instantes.'
      toast.error('Falha ao alterar a senha', text)
    }
  }

  return (
    <div className="u-col u-gap-6">
      <label className="form-label">Alterar minha senha</label>
      <PoInput
        type={show ? 'text' : 'password'}
        className="form-input"
        placeholder="Senha atual"
        value={current}
        autoComplete="current-password"
        onChange={(e) => { setCurrent(e.target.value); setMsg(null) }}
      />
      <div className="u-row u-gap-6 u-wrap u-items-center">
        <PoInput
          type={show ? 'text' : 'password'}
          className="form-input"
          style={{ flex: '1 1 160px', minWidth: 0 }}
          placeholder="Nova senha (mín. 8)"
          value={next}
          autoComplete="new-password"
          onChange={(e) => { setNext(e.target.value); setMsg(null) }}
        />
        <PoInput
          type={show ? 'text' : 'password'}
          className="form-input"
          style={{ flex: '1 1 160px', minWidth: 0 }}
          placeholder="Confirmar nova senha"
          value={confirm}
          autoComplete="new-password"
          onChange={(e) => { setConfirm(e.target.value); setMsg(null) }}
          onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); handleChange() } }}
        />
        <PoButton
          type="button"
          className="btn-mini ghost"
          title={show ? 'Ocultar' : 'Mostrar'}
          onClick={() => setShow((s) => !s)}
        >
          <i className={`fa-solid ${show ? 'fa-eye-slash' : 'fa-eye'}`}></i>
        </PoButton>
        <PoButton
          type="button"
          className="btn-mini brand"
          onClick={handleChange}
          disabled={change.isPending || next.length < 8 || !current}
        >
          {change.isPending
            ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Alterando…</>
            : <><i className="fa-solid fa-key"></i> Alterar</>}
        </PoButton>
      </div>
      {msg && (
        <span className="form-hint u-t-failed">
          <i className="fa-solid fa-triangle-exclamation u-mr-6"></i>
          {msg}
        </span>
      )}
      {!msg && <span className="form-hint">Exige a senha atual. Você só altera a sua própria senha.</span>}
    </div>
  )
}
