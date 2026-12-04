import { PoInput, PoButton } from '../components/po/Controls'
import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import axios from 'axios'
import { api } from '../lib/api'
import { useTweaks } from '../hooks/useTweaks'
import { AuthMark, AuthThemeSwitch } from '../components/auth/AuthChrome'
import type { RequestAccessRequest, RequestAccessResult } from '../types/api'

// A solicitacao coleta apenas nome + e-mail. Squad e role sao atribuidas pelo
// proprio admin na ativacao — nao ha campos de squad/perfil aqui.

interface SuccessData {
  firstName: string
  email: string
  protocol: string
}

export function RequestAccess() {
  const { tweaks, setTweak } = useTweaks()
  const [nome, setNome] = useState('')
  const [email, setEmail] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [success, setSuccess] = useState<SuccessData | null>(null)

  const light = !tweaks.dark

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setError(null)

    const displayName = nome.trim()
    const mail = email.trim()
    if (!displayName || !mail) {
      setError('Preencha nome e e-mail.')
      return
    }

    setSubmitting(true)
    try {
      const payload: RequestAccessRequest = { email: mail, displayName }
      const res = await api.post<RequestAccessResult>('/api/auth/request-access', payload)
      const protocol = '#AC-' + String(Math.floor(1000 + Math.random() * 9000))
      setSuccess({
        firstName: res.data.displayName.split(/\s+/)[0] || res.data.displayName,
        email: res.data.email,
        protocol,
      })
    } catch (err) {
      if (axios.isAxiosError(err) && err.response?.status === 409) {
        setError('Já existe uma conta ou solicitação com este e-mail.')
      } else if (axios.isAxiosError(err) && err.response?.status === 400) {
        setError(
          (err.response.data as { message?: string })?.message ?? 'Verifique os dados informados.',
        )
      } else {
        setError('Não foi possível enviar a solicitação. Verifique se a API está no ar.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className={`login-screen${light ? ' theme-light' : ''}`}>
      <AuthThemeSwitch dark={tweaks.dark} onDark={(v) => setTweak('dark', v)} />

      {/* ESQUERDA — painel de marca */}
      <aside className="login-brand">
        <div className="login-grid-bg" />
        <div className="lb-lockup">
          <AuthMark size={36} gradId="req-mark-brand" />
          <div className="lb-words">
            <b>Multi <span className="light">Agentes</span></b>
            <small>ORCHESTRATOR</small>
          </div>
        </div>

        <div className="lb-hero">
          <span className="lb-kicker">
            <i className="fa-solid fa-user-plus" /> Solicitação de acesso
          </span>
          <h1>
            Peça acesso ao <em>portal administrativo</em>
          </h1>
          <p>
            O acesso é concedido por um administrador do sistema. Informe seu nome e e-mail
            corporativo — sua solicitação será avaliada.
          </p>
          <div className="lb-steps">
            <div className="lb-step done">
              <span className="lb-step-n">1</span>
              <div>
                <b>Você envia a solicitação</b>
                <small>nome + e-mail corporativo</small>
              </div>
            </div>
            <div className="lb-step">
              <span className="lb-step-n">2</span>
              <div>
                <b>Admin avalia e aprova</b>
                <small>define sua role (user / admin) e squad</small>
              </div>
            </div>
            <div className="lb-step">
              <span className="lb-step-n">3</span>
              <div>
                <b>Você recebe o acesso</b>
                <small>e-mail com link para definir a senha</small>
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

      {/* DIREITA — formulario / sucesso */}
      <main className="login-form-wrap">
        <div className={`login-card${success ? ' req-success' : ''}`}>
          {!success && (
            <Link to="/login" className="lf-back">
              <i className="fa-solid fa-arrow-left" /> Voltar para o login
            </Link>
          )}

          <div className="lf-mark">
            <AuthMark size={34} gradId="req-mark-mobile" />
            <div>
              <b>Multi <span className="light">Agentes</span></b>
              <small>ORCHESTRATOR</small>
            </div>
          </div>

          {!success ? (
            <form onSubmit={onSubmit} noValidate>
              <div className="lf-head">
                <h2>Solicitar acesso</h2>
                <p>Preencha os campos abaixo. O administrador do sistema receberá sua solicitação.</p>
              </div>

              {error && (
                <div className="lf-error">
                  <i className="fa-solid fa-circle-exclamation" /> <span>{error}</span>
                </div>
              )}

              <div className="lf-fld">
                <label htmlFor="nome">
                  Nome completo <span className="req">*</span>
                </label>
                <div className="lf-input">
                  <i className="fa-solid fa-user" />
                  <PoInput
                    id="nome"
                    type="text"
                    placeholder="Seu nome"
                    autoComplete="name"
                    value={nome}
                    onChange={(e) => setNome(e.target.value)}
                    required
                  />
                </div>
              </div>

              <div className="lf-fld">
                <label htmlFor="email">
                  E-mail corporativo <span className="req">*</span>
                </label>
                <div className="lf-input">
                  <i className="fa-solid fa-envelope" />
                  <PoInput
                    id="email"
                    type="email"
                    placeholder="nome@totvs.com.br"
                    autoComplete="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    required
                  />
                </div>
              </div>

              <PoButton type="submit" className="lf-submit" disabled={submitting}>
                {submitting ? (
                  <>
                    <i className="fa-solid fa-circle-notch fa-spin" /> Enviando…
                  </>
                ) : (
                  <>
                    Enviar solicitação <i className="fa-solid fa-paper-plane" />
                  </>
                )}
              </PoButton>

              <div className="lf-foot">
                Já tem acesso? <Link to="/login">Entrar</Link>
              </div>
            </form>
          ) : (
            <div className="lf-success">
              <div className="lf-success-ic">
                <i className="fa-solid fa-check" />
              </div>
              <h2>Solicitação enviada!</h2>
              <p>
                Recebemos seu pedido de acesso, <span className="em">{success.firstName}</span>.
              </p>
              <div className="lf-ticket">
                <i className="fa-solid fa-ticket" /> Protocolo <b>{success.protocol}</b>
              </div>
              <div className="lf-success-next">
                <div className="t">Próximos passos</div>
                <div className="r">
                  <i className="fa-solid fa-user-shield" /> Um administrador irá avaliar sua
                  solicitação.
                </div>
                <div className="r">
                  <i className="fa-solid fa-envelope-circle-check" /> Você receberá um e-mail em{' '}
                  <b style={{ marginLeft: 4 }}>{success.email}</b>.
                </div>
                <div className="r">
                  <i className="fa-solid fa-clock" /> Prazo médio de aprovação: até 1 dia útil.
                </div>
              </div>
              <Link to="/login" className="lf-submit" style={{ textDecoration: 'none' }}>
                <i className="fa-solid fa-arrow-left" /> Voltar para o login
              </Link>
            </div>
          )}
        </div>
      </main>
    </div>
  )
}
