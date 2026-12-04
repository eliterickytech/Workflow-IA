import { PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { useBasePreflight, useUserPreflight, installPrerequisites } from '../../hooks/usePreflight'
import type { PreflightStepEvent, ProviderPreflightDto } from '../../types/api'
import '../../styles/onboarding.css'

/**
 * Tela de onboarding do desktop (RIC-139). Fase 0: base runtime (.NET SDK, Node,
 * WebView2) com instalacao user-scoped (sem admin) e barra de progresso via SignalR.
 * Fase 1: providers do usuario com veredito funcional; o gate exige >= 1 funcional,
 * com escape "Entrar mesmo assim".
 */
export function OnboardingPage() {
  const navigate = useNavigate()
  const qc = useQueryClient()
  const base = useBasePreflight()
  const userPf = useUserPreflight()

  const [steps, setSteps] = useState<PreflightStepEvent[]>([])
  const [installing, setInstalling] = useState(false)
  const [err, setErr] = useState<string | null>(null)

  const missing = (base.data?.items ?? []).filter((i) => !i.present && i.installable).map((i) => i.key)
  const canContinue = userPf.data?.ready ?? false
  const last = steps[steps.length - 1]
  const progressPct = last ? Math.round((last.index / Math.max(1, last.total)) * 100) : 0

  const runInstall = async () => {
    if (missing.length === 0 || installing) return
    setErr(null)
    setSteps([])
    setInstalling(true)
    try {
      await installPrerequisites(missing, (ev) => setSteps((prev) => [...prev, ev]))
      await qc.invalidateQueries({ queryKey: ['preflight'] })
    } catch (e) {
      setErr(e instanceof Error ? e.message : 'Falha ao instalar pre-requisitos.')
    } finally {
      setInstalling(false)
    }
  }

  return (
    <div className="ob-wrap">
      <div className="ob-card">
        <div className="ob-head">
          <h1>Preparando seu ambiente</h1>
          <p>Verificamos os pre-requisitos e instalamos o que falta — tudo por usuario, sem exigir administrador.</p>
        </div>

        <section className="ob-sec">
          <h2 className="ob-sec-title"><i className="fa-solid fa-microchip"></i> Base do ambiente</h2>
          {base.isLoading && <div>Verificando...</div>}
          {base.isError && <div className="ob-fail">Nao foi possivel verificar a base do ambiente.</div>}
          {(base.data?.items ?? []).map((item) => (
            <div key={item.key} className="ob-item">
              <span className={`ob-item-ic ${item.present ? 'ob-ok' : 'ob-miss'}`}>
                <i className={`fa-solid ${item.present ? 'fa-circle-check' : 'fa-triangle-exclamation'}`}></i>
              </span>
              <div className="ob-item-meta">
                <b>{item.key}</b>
                <small>{item.present ? (item.detail ?? 'instalado') : 'nao encontrado'}</small>
              </div>
            </div>
          ))}

          {missing.length > 0 && (
            <>
              <div className="ob-progress"><div className="ob-progress-fill" style={{ width: `${progressPct}%` }} /></div>
              <div className="ob-log">
                {steps.map((s, i) => (
                  <div key={i} className={s.status === 'Failed' ? 'ob-fail' : s.status === 'Ok' ? 'ob-ok' : undefined}>
                    [{s.index}/{s.total}] {s.label} — {s.status}{s.detail ? ` (${s.detail})` : ''}
                  </div>
                ))}
              </div>
              {err && <div className="ob-fail" style={{ marginTop: 8 }}>{err}</div>}
              <div className="ob-actions" style={{ marginTop: 12 }}>
                <PoButton type="button" className="ob-btn brand" disabled={installing} onClick={runInstall}>
                  <i className="fa-solid fa-download"></i> {installing ? 'Instalando...' : `Instalar faltantes (${missing.length}, sem admin)`}
                </PoButton>
              </div>
            </>
          )}
        </section>

        <section className="ob-sec">
          <h2 className="ob-sec-title"><i className="fa-solid fa-robot"></i> Modelos de IA</h2>
          {userPf.isLoading && <div>Verificando...</div>}
          {(userPf.data?.providers ?? []).length === 0 && !userPf.isLoading && (
            <div>Nenhuma LLM liberada para voce. Configure uma em Configuracao Pessoal.</div>
          )}
          {(userPf.data?.providers ?? []).map((p) => (
            <ProviderRow key={p.providerId} p={p} />
          ))}
        </section>

        <div className="ob-actions">
          <PoButton type="button" className="ob-btn" onClick={() => navigate('/settings/personal')}>
            <i className="fa-solid fa-gear"></i> Configurar LLM
          </PoButton>
          {canContinue ? (
            <PoButton type="button" className="ob-btn brand" onClick={() => navigate('/')}>
              <i className="fa-solid fa-arrow-right"></i> Continuar
            </PoButton>
          ) : (
            <PoButton type="button" className="ob-btn" onClick={() => navigate('/')}>
              Entrar mesmo assim
            </PoButton>
          )}
        </div>
      </div>
    </div>
  )
}

function ProviderRow({ p }: { p: ProviderPreflightDto }) {
  const state = p.functional === true ? 'ok' : p.functional === false ? 'fail' : 'miss'
  const icon = state === 'ok' ? 'fa-circle-check' : state === 'fail' ? 'fa-circle-xmark' : 'fa-circle-question'
  const label =
    state === 'ok' ? 'funcional' : state === 'fail' ? (p.cliInstalled ? 'nao autenticada' : 'CLI nao instalada') : 'nao verificavel'
  return (
    <div className="ob-item">
      <span className={`ob-item-ic ob-${state}`}><i className={`fa-solid ${icon}`}></i></span>
      <div className="ob-item-meta">
        <b>{p.displayName}{p.isDefault ? ' · ligada' : ''}</b>
        <small>{p.detail ?? label}</small>
      </div>
    </div>
  )
}
