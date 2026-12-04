import { PoButton, PoInput, PoCheckbox } from '../po/Controls'
import { useState } from 'react'
import { useAuth } from '../../lib/auth'
import { useChangeMyPassword } from '../../hooks/useUsers'
import { useToast } from '../feedback/Feedback'

/**
 * Modal self-service de troca da PRÓPRIA senha (exige a senha atual). Usa
 * PUT /api/users/{id}/password com o id do usuário logado — nunca de outro.
 * Provisório: uma tela dedicada de "Meu perfil" virá depois.
 */
export function ChangeMyPasswordModal({ onClose }: { onClose: () => void }) {
  const { user } = useAuth()
  const toast = useToast()
  const change = useChangeMyPassword()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [confirm, setConfirm] = useState('')
  const [show, setShow] = useState(false)
  const [msg, setMsg] = useState<string | null>(null)

  const submit = async (e: React.FormEvent) => {
    e.preventDefault()
    setMsg(null)
    if (next.length < 8) {
      setMsg('A nova senha deve ter no mínimo 8 caracteres.')
      return
    }
    if (next !== confirm) {
      setMsg('A confirmação não confere com a nova senha.')
      return
    }
    if (!user) return
    try {
      await change.mutateAsync({ id: user.id, currentPassword: current, newPassword: next })
      toast.success('Senha alterada', 'Sua nova senha já está valendo.')
      onClose()
    } catch (ex: unknown) {
      const e2 = ex as { response?: { data?: { message?: string }; status?: number } }
      const text =
        e2.response?.status === 401
          ? 'Senha atual incorreta.'
          : e2.response?.data?.message ?? 'Tente novamente em instantes.'
      toast.error('Falha ao alterar a senha', text)
    }
  }

  return (
    <div className="modal-scrim" onClick={onClose}>
      <form className="modal" style={{ maxWidth: 440 }} onClick={(e) => e.stopPropagation()} onSubmit={submit}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className="fa-solid fa-key"></i> Alterar minha senha
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">
          <div className="u-col u-gap-4">
            <label className="form-label">Senha atual</label>
            <PoInput
              type={show ? 'text' : 'password'}
              className="form-input"
              value={current}
              autoComplete="current-password"
              onChange={(e) => { setCurrent(e.target.value); setMsg(null) }}
              autoFocus
              required
            />
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Nova senha (mín. 8 caracteres)</label>
            <PoInput
              type={show ? 'text' : 'password'}
              className="form-input"
              value={next}
              minLength={8}
              autoComplete="new-password"
              onChange={(e) => { setNext(e.target.value); setMsg(null) }}
              required
            />
          </div>

          <div className="u-col u-gap-4">
            <label className="form-label">Confirmar nova senha</label>
            <PoInput
              type={show ? 'text' : 'password'}
              className="form-input"
              value={confirm}
              minLength={8}
              autoComplete="new-password"
              onChange={(e) => { setConfirm(e.target.value); setMsg(null) }}
              required
            />
          </div>

          <label className="u-row u-items-center u-gap-6">
            <PoCheckbox type="checkbox" checked={show} onChange={(e) => setShow(e.target.checked)} />
            <span className="u-fs-12">Mostrar senhas</span>
          </label>

          {msg && (
            <span className="form-hint u-t-failed">
              <i className="fa-solid fa-triangle-exclamation u-mr-6"></i>
              {msg}
            </span>
          )}
        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={change.isPending}>
            Fechar
          </PoButton>
          <PoButton type="submit" className="btn-mini brand" disabled={change.isPending}>
            {change.isPending
              ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Alterando…</>
              : <><i className="fa-solid fa-check"></i> Alterar senha</>}
          </PoButton>
        </div>
      </form>
    </div>
  )
}
