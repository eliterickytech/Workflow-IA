import { PoInput, PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import { useToast } from '../../components/feedback/Feedback'
import { useAuth } from '../../lib/auth'
import {
  useAccessRequestQueue,
  useApproveAccessRequest,
  useRejectAccessRequest,
} from '../../hooks/useAccessRequests'

// RIC-78: fila de solicitacoes de acesso do admin. O backend ja isola por area
// (admin ve a area ativa; Admin Global ve todas), entao a pagina so lista o que
// vier de GET /api/access-requests?status=pending.

export function AccessRequestsQueuePage() {
  const { isAdmin } = useAuth()
  const toast = useToast()
  const queue = useAccessRequestQueue('pending')
  const approve = useApproveAccessRequest()
  const reject = useRejectAccessRequest()

  const [rejectingId, setRejectingId] = useState<string | null>(null)
  const [reason, setReason] = useState('')

  async function onApprove(id: string, name: string) {
    try {
      await approve.mutateAsync(id)
      toast.success('Solicitacao aprovada', `${name} recebeu acesso a area.`)
    } catch {
      toast.error('Nao foi possivel aprovar', 'Verifique se voce e admin desta area.')
    }
  }

  async function onReject(id: string, name: string) {
    try {
      await reject.mutateAsync({ id, reason: reason.trim() || undefined })
      toast.info('Solicitacao recusada', `${name} foi notificado.`)
      setRejectingId(null)
      setReason('')
    } catch {
      toast.error('Nao foi possivel recusar', 'Tente novamente.')
    }
  }

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Solicitacoes de acesso</h1>
          <p className="muted">Aprove ou recuse os pedidos de acesso a sua area.</p>
        </div>
      </header>

      {queue.isLoading ? (
        <div className="page-loading">
          <i className="fa-solid fa-circle-notch fa-spin" /> &nbsp;Carregando…
        </div>
      ) : queue.isError ? (
        <div className="lf-error">
          <i className="fa-solid fa-circle-exclamation" /> Nao foi possivel carregar a fila.
        </div>
      ) : !queue.data || queue.data.length === 0 ? (
        <div className="empty-state">
          <i className="fa-solid fa-inbox" />
          <p>Nenhuma solicitacao pendente.</p>
        </div>
      ) : (
        <div className="card-grid">
          {queue.data.map((r) => (
            <article key={r.id} className="card ar-card">
              <div className="ar-card-head">
                <b>{r.displayName}</b>
                <span className="muted">{r.email}</span>
              </div>
              <div className="ar-card-meta">
                <span className="chip">{r.areaName ?? 'Area'}</span>
                <span className="muted">{new Date(r.createdAt).toLocaleString('pt-BR')}</span>
              </div>
              {r.justification && <p className="ar-just">“{r.justification}”</p>}

              {rejectingId === r.id ? (
                <div className="ar-reject">
                  <PoInput
                    type="text"
                    placeholder="Motivo (opcional)"
                    value={reason}
                    onChange={(e) => setReason(e.target.value)}
                    autoFocus
                  />
                  <div className="ar-actions">
                    <PoButton
                      className="btn btn-danger"
                      disabled={reject.isPending}
                      onClick={() => onReject(r.id, r.displayName)}
                    >
                      Confirmar recusa
                    </PoButton>
                    <PoButton className="btn btn-ghost" onClick={() => { setRejectingId(null); setReason('') }}>
                      Cancelar
                    </PoButton>
                  </div>
                </div>
              ) : isAdmin ? (
                <div className="ar-actions">
                  <PoButton
                    className="btn btn-primary"
                    disabled={approve.isPending}
                    onClick={() => onApprove(r.id, r.displayName)}
                  >
                    <i className="fa-solid fa-check" /> Aprovar
                  </PoButton>
                  <PoButton className="btn btn-ghost" onClick={() => setRejectingId(r.id)}>
                    <i className="fa-solid fa-xmark" /> Recusar
                  </PoButton>
                </div>
              ) : null}
            </article>
          ))}
        </div>
      )}
    </div>
  )
}
