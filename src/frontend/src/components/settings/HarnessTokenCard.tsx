import { PoButton } from '../po/Controls'
// Token do harness (RIC-277): o que autentica o VS Code / terminal aberto a mao na API e no
// gateway MCP. Um por pessoa e por projeto, revogavel pelo Portal.
import axios from 'axios'
import { Link } from 'react-router-dom'
import { useConfirm, useToast } from '../feedback/Feedback'
import {
  useGenerateHarnessToken,
  useHarnessTokenStatus,
  useRevokeHarnessToken,
} from '../../hooks/useHarnessToken'

function when(iso?: string | null): string {
  if (!iso) return ''
  const d = new Date(iso)
  return isNaN(+d) ? '' : d.toLocaleString('pt-BR')
}

export function HarnessTokenCard() {
  const confirm = useConfirm()
  const toast = useToast()
  const status = useHarnessTokenStatus()
  const generate = useGenerateHarnessToken()
  const revoke = useRevokeHarnessToken()
  const busy = generate.isPending || revoke.isPending

  const needsRealLogin = axios.isAxiosError(status.error) && status.error.response?.status === 401

  const onGenerate = async () => {
    if (status.data?.hasToken) {
      const ok = await confirm({
        title: 'Gerar outro token',
        message: 'O token atual deixa de valer na hora. Sessões do harness abertas com ele passam a receber 401 até lerem o novo.',
        confirmLabel: 'Gerar outro',
        tone: 'warn',
        icon: 'fa-key',
      })
      if (!ok) return
    }
    try {
      await generate.mutateAsync()
      toast.success('Token do harness gerado', 'Para usar a CLI ou o MCP diretamente, sincronize o ambiente local.')
    } catch {
      toast.error('Não foi possível gerar o token', 'Confira se a API está no ar e se você entrou com o seu usuário.')
    }
  }

  const onRevoke = async () => {
    const ok = await confirm({
      title: 'Revogar token do harness',
      message: 'A API passa a recusar este token imediatamente, em qualquer máquina para onde ele tenha sido copiado.',
      confirmLabel: 'Revogar',
      tone: 'danger',
      icon: 'fa-ban',
    })
    if (!ok) return
    try {
      await revoke.mutateAsync()
      toast.success('Token revogado')
    } catch {
      toast.error('Não foi possível revogar o token')
    }
  }

  return (
    <div className="pset-card">
      <div className="pset-row">
        <div className="pset-main">
          <div className="pset-label">Token do harness</div>
          {needsRealLogin ? (
            <>
              <div className="pset-val">Entre com o seu usuário para gerar</div>
              <div className="pset-desc">
                O token é seu e do projeto em que você entrou. Com o acesso de desenvolvimento (sem login), o Portal não sabe quem você é.
              </div>
            </>
          ) : status.data ? (
            <>
              <div className="pset-val">
                {status.data.hasToken
                  ? `Ativo para ${status.data.email}${status.data.issuedAt ? ` desde ${when(status.data.issuedAt)}` : ''}`
                  : `Nenhum token para ${status.data.email}`}
              </div>
              <div className="pset-desc">
                Autentica a CLI e o MCP neste projeto. A sincronização grava a credencial cifrada no perfil local do usuário.
              </div>
            </>
          ) : (
            <div className="pset-val">{status.isLoading ? 'Carregando…' : 'Situação indisponível'}</div>
          )}
        </div>
        <div className="pset-right">
          {needsRealLogin ? (
            <Link className="btn-mini brand" to="/login">
              <i className="fa-solid fa-right-to-bracket"></i> Entrar
            </Link>
          ) : (
            <>
              <PoButton type="button" className="btn-mini brand" disabled={busy || !status.data} onClick={() => void onGenerate()}>
                <i className="fa-solid fa-key"></i> {status.data?.hasToken ? 'Gerar outro' : 'Gerar'}
              </PoButton>
              {status.data?.hasToken && (
                <PoButton type="button" className="btn-mini ghost" disabled={busy} onClick={() => void onRevoke()}>
                  <i className="fa-solid fa-ban"></i> Revogar
                </PoButton>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  )
}
