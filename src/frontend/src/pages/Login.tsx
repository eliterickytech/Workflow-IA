import { PoInput, PoButton, PoCheckbox } from '../components/po/Controls'
import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useNavigate, useLocation } from 'react-router-dom'
import axios from 'axios'
import { useAuth } from '../lib/auth'
import { useTweaks } from '../hooks/useTweaks'
import { AuthMark, AuthThemeSwitch } from '../components/auth/AuthChrome'
import { GuidedTour, type TourStep } from '../components/tour/GuidedTour'

// Passos do tour guiado da tela de Login (RIC-194). O robozinho apresenta a
// tela na primeira visita; o botao flutuante permite rever quando quiser.
const LOGIN_TOUR_STEPS: TourStep[] = [
  {
    title: 'Olá! Eu sou o seu guia por aqui.',
    text: 'Bem-vindo ao Multi Agentes Orchestrator. Vou te mostrar rapidinho o que você encontra nesta tela — pode pular quando quiser.',
  },
  {
    target: '.lb-hero',
    title: 'O que é o portal',
    text: 'Aqui você orquestra agentes de IA para desenvolvimento: workflows, execuções em tempo real, custos e ROI, tudo num único console.',
    placement: 'right',
  },
  {
    target: '#email',
    title: 'Entre com sua conta corporativa',
    text: 'Use seu e-mail TOTVS e senha cadastrados. Marque "Manter conectado" para não precisar entrar de novo a cada visita.',
    placement: 'top',
  },
  {
    target: '.lf-submit',
    title: 'Pronto para entrar',
    text: 'Depois de preencher as credenciais, é só clicar aqui. Se preferir, logo abaixo dá para entrar com a conta Google corporativa.',
    placement: 'top',
  },
  {
    target: '.lf-foot',
    title: 'Ainda não tem acesso?',
    text: 'Clique em "Solicitar acesso" e um administrador vai liberar o seu usuário. Você recebe a confirmação assim que for aprovado.',
    placement: 'top',
  },
]

// Client ID do OAuth Web (Google Cloud Console). Sem ele o botao Google nao
// aparece e o login segue so com email/senha (placeholder de SSO).
const GOOGLE_CLIENT_ID = import.meta.env.VITE_GOOGLE_CLIENT_ID as string | undefined

// Tipagem minima do Google Identity Services (window.google.accounts.id).
interface GoogleIdApi {
  accounts: {
    id: {
      initialize: (config: {
        client_id: string
        callback: (r: { credential?: string }) => void
        hd?: string
      }) => void
      renderButton: (el: HTMLElement, options: Record<string, unknown>) => void
    }
  }
}
declare global {
  interface Window {
    google?: GoogleIdApi
  }
}

let gisPromise: Promise<void> | null = null
function loadGis(): Promise<void> {
  if (gisPromise) return gisPromise
  gisPromise = new Promise<void>((resolve, reject) => {
    if (window.google?.accounts?.id) {
      resolve()
      return
    }
    const s = document.createElement('script')
    s.src = 'https://accounts.google.com/gsi/client'
    s.async = true
    s.defer = true
    s.onload = () => resolve()
    s.onerror = () => reject(new Error('Falha ao carregar o Google Identity Services.'))
    document.head.appendChild(s)
  })
  return gisPromise
}

export function Login() {
  const { login, loginWithGoogle } = useAuth()
  const { tweaks, setTweak } = useTweaks()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPwd, setShowPwd] = useState(false)
  const [remember, setRemember] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [info, setInfo] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const googleBtnRef = useRef<HTMLDivElement>(null)

  const from = (location.state as { from?: string } | null)?.from ?? '/'

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setError(null)
    setInfo(null)
    setSubmitting(true)
    try {
      await login(email, password)
      navigate(from, { replace: true })
    } catch (err) {
      if (axios.isAxiosError(err) && err.response?.status === 401) {
        setError('E-mail ou senha inválidos.')
      } else {
        setError('Não foi possível entrar. Verifique se a API está no ar.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  const handleGoogleCredential = useCallback(
    async (idToken: string) => {
      setError(null)
      setInfo(null)
      setSubmitting(true)
      try {
        await loginWithGoogle(idToken)
        navigate(from, { replace: true })
      } catch (err) {
        if (axios.isAxiosError(err) && err.response?.status === 403) {
          setInfo(
            (err.response.data as { message?: string })?.message ??
              'Sua conta foi criada e aguarda ativação por um administrador.',
          )
        } else if (axios.isAxiosError(err) && err.response?.status === 401) {
          setError('Não foi possível entrar com o Google.')
        } else {
          setError('Falha no login com o Google.')
        }
      } finally {
        setSubmitting(false)
      }
    },
    [loginWithGoogle, navigate, from],
  )

  useEffect(() => {
    if (!GOOGLE_CLIENT_ID) return
    let cancelled = false
    loadGis()
      .then(() => {
        if (cancelled || !googleBtnRef.current || !window.google) return
        window.google.accounts.id.initialize({
          client_id: GOOGLE_CLIENT_ID,
          callback: (r) => {
            if (r.credential) handleGoogleCredential(r.credential)
          },
          hd: 'totvs.com.br',
        })
        window.google.accounts.id.renderButton(googleBtnRef.current, {
          theme: 'outline',
          size: 'large',
          text: 'continue_with',
          shape: 'pill',
          width: 300,
        })
      })
      .catch(() => {
        /* GIS indisponivel (rede/bloqueio): segue so com login local. */
      })
    return () => {
      cancelled = true
    }
  }, [handleGoogleCredential])

  const light = !tweaks.dark

  return (
    <div className={`login-screen${light ? ' theme-light' : ''}`}>
      <GuidedTour tourId="login" steps={LOGIN_TOUR_STEPS} />
      <AuthThemeSwitch dark={tweaks.dark} onDark={(v) => setTweak('dark', v)} />

      {/* ESQUERDA — painel de marca */}
      <aside className="login-brand">
        <div className="login-grid-bg" />
        <div className="lb-lockup">
          <AuthMark size={36} gradId="login-mark-brand" />
          <div className="lb-words">
            <b>
              Multi <span className="light">Agentes</span>
            </b>
            <small>ORCHESTRATOR</small>
          </div>
        </div>

        <div className="lb-hero">
          <span className="lb-kicker">
            <i className="fa-solid fa-robot" /> Portal Administrativo
          </span>
          <h1>
            Orquestração de <em>agentes de IA</em> para desenvolvimento de software
          </h1>
          <p>
            Acompanhe execuções em tempo real, custos, throughput e o ROI da IA — tudo num
            único console.
          </p>
          <div className="lb-feats">
            <div className="lb-feat">
              <span className="lb-feat-ic" style={{ background: '#0c9abe' }}>
                <i className="fa-solid fa-diagram-project" />
              </span>
              <div>
                <b>Workflows orquestrados</b>
                <small>basic · middle · sdd-simple com Mesa Redonda</small>
              </div>
            </div>
            <div className="lb-feat">
              <span className="lb-feat-ic" style={{ background: '#8753de' }}>
                <i className="fa-solid fa-gauge-high" />
              </span>
              <div>
                <b>Dashboard ao vivo</b>
                <small>KPIs operacionais e visão executiva</small>
              </div>
            </div>
            <div className="lb-feat">
              <span className="lb-feat-ic" style={{ background: '#00acac' }}>
                <i className="fa-solid fa-shield-halved" />
              </span>
              <div>
                <b>Auditoria e segurança</b>
                <small>logs estruturados, JWT, controle por squad</small>
              </div>
            </div>
          </div>
        </div>

        <div className="lb-foot">
          <span>TOTVS Tecnologia</span>
          <span className="sep" />
          <span>© 2026 Multi Agentes</span>
        </div>
      </aside>

      {/* DIREITA — formulario */}
      <main className="login-form-wrap">
        <form className="login-card" onSubmit={onSubmit} autoComplete="on" noValidate>
          <div className="lf-mark">
            <AuthMark size={34} gradId="login-mark-mobile" />
            <div>
              <b>
                Multi <span className="light">Agentes</span>
              </b>
              <small>ORCHESTRATOR</small>
            </div>
          </div>

          <div className="lf-head">
            <h2>Entrar</h2>
            <p>Acesse o portal administrativo com sua conta TOTVS.</p>
          </div>

          {error && (
            <div className="lf-error">
              <i className="fa-solid fa-circle-exclamation" /> <span>{error}</span>
            </div>
          )}
          {info && (
            <div className="lf-info">
              <i className="fa-solid fa-circle-info" /> <span>{info}</span>
            </div>
          )}

          <div className="lf-fld">
            <label htmlFor="email">E-mail corporativo</label>
            <div className="lf-input">
              <i className="fa-solid fa-envelope" />
              <PoInput
                id="email"
                name="email"
                type="email"
                placeholder="nome@totvs.com.br"
                autoComplete="username"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
              />
            </div>
          </div>

          <div className="lf-fld">
            <label htmlFor="password">Senha</label>
            <div className="lf-input">
              <i className="fa-solid fa-lock" />
              <PoInput
                id="password"
                name="password"
                type={showPwd ? 'text' : 'password'}
                placeholder="••••••••••"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
              />
              <PoButton
                type="button"
                className="lf-eye"
                onClick={() => setShowPwd((v) => !v)}
                aria-label={showPwd ? 'Ocultar senha' : 'Mostrar senha'}
              >
                <i className={showPwd ? 'fa-solid fa-eye-slash' : 'fa-solid fa-eye'} />
              </PoButton>
            </div>
          </div>

          <div className="lf-row">
            <label className="lf-check">
              <PoCheckbox
                type="checkbox"
                checked={remember}
                onChange={(e) => setRemember(e.target.checked)}
              />
              <span className="box">
                <i className="fa-solid fa-check" />
              </span>{' '}
              Manter conectado
            </label>
            <PoButton
              type="button"
              className="lf-link"
              onClick={() =>
                setInfo('Para redefinir sua senha, procure um administrador do portal.')
              }
            >
              Esqueceu a senha?
            </PoButton>
          </div>

          <PoButton type="submit" className="lf-submit" disabled={submitting}>
            {submitting ? (
              <>
                <i className="fa-solid fa-circle-notch fa-spin" /> Entrando…
              </>
            ) : (
              <>
                Entrar <i className="fa-solid fa-arrow-right" />
              </>
            )}
          </PoButton>

          <div className="lf-divider">OU</div>

          {GOOGLE_CLIENT_ID ? (
            <div ref={googleBtnRef} className="lf-google" />
          ) : (
            <PoButton
              type="button"
              className="lf-sso"
              disabled
              title="Indisponível no momento"
            >
              <i className="fa-solid fa-id-badge" /> Entrar com SSO TOTVS{' '}
              <span className="soon">em breve</span>
            </PoButton>
          )}

          <div className="lf-foot">
            Não tem acesso?{' '}
            <PoButton type="button" onClick={() => navigate('/request-access')}>
              Solicitar acesso
            </PoButton>
          </div>
        </form>
      </main>
    </div>
  )
}
