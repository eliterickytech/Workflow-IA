import { PoInput, PoButton } from '../components/po/Controls'
import { useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import axios from 'axios'
import { api } from '../lib/api'
import { useTweaks } from '../hooks/useTweaks'
import { AuthMark, AuthThemeSwitch } from '../components/auth/AuthChrome'
import type { PasswordSetupInfoDto, SetPasswordRequest } from '../types/api'

const STRENGTH_LABELS = ['', 'Fraca', 'Razoável', 'Boa', 'Forte']

// Requisitos espelham a politica do backend (PasswordPolicy: min 8 + maiuscula,
// minuscula, numero e simbolo). O backend continua sendo a fonte de verdade.
function checkPassword(pwd: string, pwd2: string) {
  return {
    len: pwd.length >= 8,
    upper: /[A-Z]/.test(pwd),
    lower: /[a-z]/.test(pwd),
    num: /[0-9]/.test(pwd),
    sym: /[^A-Za-z0-9]/.test(pwd),
    match: pwd.length > 0 && pwd === pwd2,
  }
}

function initials(name: string): string {
  return (
    name
      .split(/\s+/)
      .filter(Boolean)
      .map((p) => p[0])
      .slice(0, 2)
      .join('')
      .toUpperCase() || '?'
  )
}

export function DefinirSenha() {
  const { tweaks, setTweak } = useTweaks()
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''

  const [loading, setLoading] = useState(() => token !== '')
  const [account, setAccount] = useState<PasswordSetupInfoDto | null>(null)
  const [tokenError, setTokenError] = useState<string | null>(() =>
    token ? null : 'Link inválido: token ausente.',
  )

  const [pwd, setPwd] = useState('')
  const [pwd2, setPwd2] = useState('')
  const [showPwd, setShowPwd] = useState(false)
  const [showPwd2, setShowPwd2] = useState(false)
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [success, setSuccess] = useState(false)

  const light = !tweaks.dark

  // Valida o token ao montar e resolve para quem e a senha.
  useEffect(() => {
    if (!token) return
    let active = true
    api
      .get<PasswordSetupInfoDto>('/api/auth/password-setup', { params: { token } })
      .then((res) => {
        if (active) setAccount(res.data)
      })
      .catch(() => {
        if (active) setTokenError('Este link de definição de senha é inválido ou já expirou.')
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [token])

  const checks = useMemo(() => checkPassword(pwd, pwd2), [pwd, pwd2])
  const allOk = Object.values(checks).every(Boolean)
  const filled = [checks.len, checks.upper, checks.lower, checks.num, checks.sym].filter(Boolean).length
  const score = pwd.length === 0 ? 0 : Math.min(4, Math.max(0, filled - 1))

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setSubmitError(null)
    if (!checks.match) {
      setSubmitError('As senhas não coincidem.')
      return
    }
    if (!allOk) return
    setSubmitting(true)
    try {
      const payload: SetPasswordRequest = { token, password: pwd }
      await api.post('/api/auth/password-setup', payload)
      setSuccess(true)
    } catch (err) {
      if (axios.isAxiosError(err) && err.response?.status === 404) {
        setTokenError('Este link de definição de senha é inválido ou já expirou.')
      } else if (axios.isAxiosError(err) && err.response?.status === 400) {
        setSubmitError(
          (err.response.data as { message?: string })?.message ?? 'Senha rejeitada pela política.',
        )
      } else {
        setSubmitError('Não foi possível definir a senha. Verifique se a API está no ar.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  const reqItem = (ok: boolean, label: string) => (
    <li className={ok ? 'ok' : ''}>
      <i className={ok ? 'fa-solid fa-circle-check' : 'fa-regular fa-circle'} /> {label}
    </li>
  )

  return (
    <div className={`login-screen${light ? ' theme-light' : ''}`}>
      <AuthThemeSwitch dark={tweaks.dark} onDark={(v) => setTweak('dark', v)} />

      {/* ESQUERDA — painel de marca */}
      <aside className="login-brand">
        <div className="login-grid-bg" />
        <div className="lb-lockup">
          <AuthMark size={36} gradId="pwd-mark-brand" />
          <div className="lb-words">
            <b>
              Multi <span className="light">Agentes</span>
            </b>
            <small>ORCHESTRATOR</small>
          </div>
        </div>

        <div className="lb-hero">
          <span className="lb-kicker">
            <i className="fa-solid fa-lock" /> Segurança da conta
          </span>
          <h1>
            Defina sua <em>nova senha</em>
          </h1>
          <p>
            Escolha uma senha forte e exclusiva. Ela protege seu acesso ao portal e às operações
            dos agentes de IA.
          </p>
          <div className="lb-steps">
            <div className="lb-step done">
              <span className="lb-step-n">
                <i className="fa-solid fa-check" style={{ fontSize: 12 }} />
              </span>
              <div>
                <b>Link verificado</b>
                <small>token válido e seguro</small>
              </div>
            </div>
            <div className="lb-step">
              <span className="lb-step-n">2</span>
              <div>
                <b>Crie a nova senha</b>
                <small>mín. 8 caracteres, forte</small>
              </div>
            </div>
            <div className="lb-step">
              <span className="lb-step-n">3</span>
              <div>
                <b>Acesse o portal</b>
                <small>com a senha definida</small>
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

      {/* DIREITA — formulario / estados */}
      <main className="login-form-wrap">
        <div className="login-card">
          <div className="lf-mark">
            <AuthMark size={34} gradId="pwd-mark-mobile" />
            <div>
              <b>
                Multi <span className="light">Agentes</span>
              </b>
              <small>ORCHESTRATOR</small>
            </div>
          </div>

          {loading ? (
            <div className="lf-head">
              <p>
                <i className="fa-solid fa-circle-notch fa-spin" /> Validando o link…
              </p>
            </div>
          ) : tokenError ? (
            <div className="lf-success">
              <div className="lf-success-ic" style={{ background: 'linear-gradient(135deg,#ff7a76,#ff5b57)' }}>
                <i className="fa-solid fa-link-slash" />
              </div>
              <h2>Link inválido</h2>
              <p>{tokenError}</p>
              <Link to="/login" className="lf-submit" style={{ textDecoration: 'none' }}>
                <i className="fa-solid fa-arrow-right-to-bracket" /> Ir para o login
              </Link>
            </div>
          ) : success ? (
            <div className="lf-success">
              <div className="lf-success-ic">
                <i className="fa-solid fa-circle-check" />
              </div>
              <h2>Senha definida!</h2>
              <p>
                Tudo pronto, <span className="em">{account ? account.displayName.split(/\s+/)[0] : ''}</span>. Sua
                senha foi configurada e sua conta está ativa.
              </p>
              <Link to="/login" className="lf-submit" style={{ textDecoration: 'none' }}>
                <i className="fa-solid fa-arrow-right-to-bracket" /> Ir para o login
              </Link>
            </div>
          ) : (
            <form onSubmit={onSubmit} noValidate>
              {account && (
                <div className="lf-acct">
                  <span className="av">{initials(account.displayName)}</span> Definindo senha para{' '}
                  <b>{account.email}</b>
                </div>
              )}

              <div className="lf-head">
                <h2>Definir nova senha</h2>
                <p>Crie uma senha forte para concluir o acesso à sua conta.</p>
              </div>

              {submitError && (
                <div className="lf-error">
                  <i className="fa-solid fa-circle-exclamation" /> <span>{submitError}</span>
                </div>
              )}

              <div className="lf-fld">
                <label htmlFor="senha">Nova senha</label>
                <div className="lf-input">
                  <i className="fa-solid fa-lock" />
                  <PoInput
                    id="senha"
                    type={showPwd ? 'text' : 'password'}
                    placeholder="Crie sua senha"
                    autoComplete="new-password"
                    value={pwd}
                    onChange={(e) => setPwd(e.target.value)}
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

              <div className={`lf-strength${score ? ' s' + score : ''}`}>
                <div className="lf-bars">
                  <span />
                  <span />
                  <span />
                  <span />
                </div>
                <div className="lf-strength-label">
                  {pwd.length === 0 ? 'Força da senha' : `Senha ${STRENGTH_LABELS[score]}`}
                </div>
              </div>

              <ul className="lf-reqs">
                {reqItem(checks.len, '8+ caracteres')}
                {reqItem(checks.upper, 'Letra maiúscula')}
                {reqItem(checks.lower, 'Letra minúscula')}
                {reqItem(checks.num, 'Número')}
                {reqItem(checks.sym, 'Símbolo')}
                {reqItem(checks.match, 'Confirmação igual')}
              </ul>

              <div className="lf-fld">
                <label htmlFor="senha2">Confirmar senha</label>
                <div
                  className={`lf-input${pwd2.length ? (checks.match ? ' match-ok' : ' match-bad') : ''}`}
                >
                  <i className="fa-solid fa-lock" />
                  <PoInput
                    id="senha2"
                    type={showPwd2 ? 'text' : 'password'}
                    placeholder="Repita a senha"
                    autoComplete="new-password"
                    value={pwd2}
                    onChange={(e) => setPwd2(e.target.value)}
                    required
                  />
                  <PoButton
                    type="button"
                    className="lf-eye"
                    onClick={() => setShowPwd2((v) => !v)}
                    aria-label={showPwd2 ? 'Ocultar senha' : 'Mostrar senha'}
                  >
                    <i className={showPwd2 ? 'fa-solid fa-eye-slash' : 'fa-solid fa-eye'} />
                  </PoButton>
                </div>
              </div>

              <PoButton type="submit" className="lf-submit" disabled={!allOk || submitting}>
                {submitting ? (
                  <>
                    <i className="fa-solid fa-circle-notch fa-spin" /> Salvando…
                  </>
                ) : (
                  <>
                    Definir senha e entrar <i className="fa-solid fa-arrow-right" />
                  </>
                )}
              </PoButton>

              <div className="lf-foot-hint">
                <i className="fa-solid fa-shield-halved" /> Sua senha é armazenada com hash — nem o
                admin a vê.
              </div>
            </form>
          )}
        </div>
      </main>
    </div>
  )
}
