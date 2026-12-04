import { PoButton } from '../po/Controls'
import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { useAuth } from '../../lib/auth'
import { fetchBasePreflightAnonymous } from '../../lib/preflightBoot'
import { installPrerequisites } from '../../hooks/usePreflight'
import type { BasePreflightDto, PreflightStepEvent } from '../../types/api'

type Phase = 'checking' | 'gate' | 'pass'

/**
 * Gate de Fase 0 ANTES do login (desktop empacotado): verifica os pre-requisitos de
 * runtime (.NET SDK, Node) pela collection `prerequisites`. Faltando algum, informa e
 * pede permissao explicita (o clique em Instalar) antes de seguir para o login. Fora do
 * desktop empacotado o endpoint responde 401, o gate libera direto (fluxo web normal).
 */
export function PreflightBootGate({ children }: { children: ReactNode }) {
  const { isAuthenticated, loading: authLoading } = useAuth()
  const [phase, setPhase] = useState<Phase>('checking')
  const [base, setBase] = useState<BasePreflightDto | null>(null)
  const [steps, setSteps] = useState<PreflightStepEvent[]>([])
  const [installing, setInstalling] = useState(false)
  const [err, setErr] = useState<string | null>(null)

  const check = useCallback(async () => {
    setPhase('checking')
    const data = await fetchBasePreflightAnonymous()
    if (!data || data.allPresent) {
      setPhase('pass')
      return
    }
    setBase(data)
    setPhase('gate')
  }, [])

  useEffect(() => {
    if (authLoading) return
    if (isAuthenticated) {
      setPhase('pass')
      return
    }
    void check()
  }, [authLoading, isAuthenticated, check])

  if (authLoading || phase === 'checking') {
    return (
      <div className="page-loading">
        <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Verificando pre-requisitos…
      </div>
    )
  }

  if (phase === 'pass') return <>{children}</>

  const missing = (base?.items ?? []).filter((item) => !item.present)
  const installable = missing.filter((item) => item.installable).map((item) => item.key)
  const last = steps[steps.length - 1]
  const pct = last ? Math.round((last.index / Math.max(1, last.total)) * 100) : 0

  const runInstall = async () => {
    if (installable.length === 0 || installing) return
    setErr(null)
    setSteps([])
    setInstalling(true)
    try {
      await installPrerequisites(installable, (ev) => setSteps((prev) => [...prev, ev]))
      await check()
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Falha ao instalar pre-requisitos.')
    } finally {
      setInstalling(false)
    }
  }

  const glyph = (status: string) => (status === 'Ok' ? '[ok]' : status === 'Failed' ? '[x]' : '...')

  return (
    <div className="pfboot">
      <div className="pfboot-card">
        <h1 className="pfboot-title">Pre-requisitos do ambiente</h1>
        <p className="pfboot-lede">
          Antes de entrar, o Multi Agentes precisa destes componentes instalados nesta maquina.
          A instalacao e por usuario (sem admin) e so ocorre com a sua permissao.
        </p>

        <ul className="pfboot-list">
          {missing.map((item) => (
            <li key={item.key} className="pfboot-item">
              <i className="fa-solid fa-triangle-exclamation" aria-hidden="true"></i>
              <span className="pfboot-item-key">{item.key}</span>
              <span className="pfboot-item-detail">{item.detail ?? 'nao instalado'}</span>
            </li>
          ))}
        </ul>

        {installable.length > 0 ? (
          <PoButton type="button" className="pfboot-btn" onClick={runInstall} disabled={installing}>
            {installing ? 'Instalando…' : `Permitir e instalar (${installable.length}) — sem admin`}
          </PoButton>
        ) : (
          <p className="pfboot-manual">
            Estes itens precisam ser instalados manualmente antes de continuar.
          </p>
        )}

        {installing && (
          <div className="pfboot-progress" role="progressbar" aria-valuenow={pct}>
            <div className="pfboot-bar" style={{ width: `${pct}%` }} />
          </div>
        )}

        {steps.length > 0 && (
          <pre className="pfboot-log">
            {steps
              .map((s) => `${glyph(s.status)} ${s.label}${s.detail ? ` — ${s.detail}` : ''}`)
              .join('\n')}
          </pre>
        )}

        {err && <p className="pfboot-err">{err}</p>}
      </div>
    </div>
  )
}
