import { PoButton } from '../po/Controls'
// AppShell.tsx — casca do portal: aplica classes/vars de tema no root, compoe
// Header + Sidebar + area de conteudo (Outlet). Espelha o App() do template.
import { useEffect, useRef, useState } from 'react'
import type { CSSProperties } from 'react'
import { Outlet, useLocation, useNavigate } from 'react-router-dom'
import { Header } from './Header'
import { Sidebar } from './Sidebar'
import { TweaksPanel } from './TweaksPanel'
import { useTweaks, PRIMARY_PRESETS } from '../../hooks/useTweaks'
import { useAuth } from '../../lib/auth'
import { ChromeContext } from '../../lib/chrome'
import { useVerifyReadiness } from '../../hooks/usePreflight'

/** Aviso de onboarding incompleto (wizard RIC-17, fundido no hub Settings). Nao
 *  trava o login — so sinaliza a pendencia e leva para o Ambiente em Settings. */
function OnboardingBanner() {
  const { user } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()
  if (!user?.needsConfiguration || location.pathname === '/settings/personal') return null
  return (
    <div className="modal-warn u-row u-items-center u-gap-8" style={{ margin: '0 0 16px' }}>
      <i className="fa-solid fa-triangle-exclamation"></i>
      <span>Sua configuração pessoal está incompleta (caminhos, tracker e/ou repositório).</span>
      <PoButton type="button" className="btn-mini brand xs u-ml-auto" onClick={() => navigate('/settings/personal')}>
        Configurar agora
      </PoButton>
    </div>
  )
}

type CSSVars = CSSProperties & Record<`--${string}`, string | number>

export function AppShell() {
  const { tweaks, setTweak } = useTweaks()
  const [min, setMin] = useState(() => window.matchMedia('(max-width: 960px)').matches)

  // Verificacao pos-login (RIC-165): re-sonda a LLM padrao e concilia as notificacoes de
  // pre-requisito no sino. O ref existe porque o StrictMode monta duas vezes em dev e a
  // verificacao pode disparar um smoke real na CLI — duas execucoes concorrentes competiam
  // entre si e ainda cobravam dobrado.
  const { mutate: verifyReadiness } = useVerifyReadiness()
  const verified = useRef(false)
  useEffect(() => {
    if (verified.current) return
    verified.current = true
    verifyReadiness()
  }, [verifyReadiness])

  const preset = PRIMARY_PRESETS[tweaks.primary] ?? PRIMARY_PRESETS['#0c9abe']
  const rootStyle: CSSVars = {
    '--tt-primary': tweaks.primary,
    '--tt-primary-deep': preset.deep,
    '--tt-primary-soft': preset.soft,
    '--brand-gradient': preset.grad,
    '--wf-sdd': tweaks.primary,
  }

  return (
    <ChromeContext.Provider value={{ tweaks, setTweak }}>
      <div
        className={`rt-app${min ? ' is-min' : ''}${tweaks.dark ? ' theme-dark' : ''} density-${tweaks.density} wfstyle-${tweaks.wfStyle}`}
        style={rootStyle}
      >
        <Header onToggleSidebar={() => setMin((m) => !m)} dark={tweaks.dark} onToggleTheme={() => setTweak('dark', !tweaks.dark)} />
        <Sidebar minified={min} onToggleMin={() => setMin((m) => !m)} />
        {!min && <PoButton className="sidebar-backdrop" aria-label="Fechar menu lateral" onClick={() => setMin(true)} />}
        <div className="rt-content">
          <OnboardingBanner />
          <Outlet />
        </div>
        <TweaksPanel tweaks={tweaks} setTweak={setTweak} />
      </div>
    </ChromeContext.Provider>
  )
}
