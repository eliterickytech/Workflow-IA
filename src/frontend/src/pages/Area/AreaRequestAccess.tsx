import { PoInput, PoButton } from '../../components/po/Controls'
import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import axios from 'axios'
import { useTweaks } from '../../hooks/useTweaks'
import { AuthMark, AuthThemeSwitch } from '../../components/auth/AuthChrome'
import { useResolveArea, useCreateAccessRequest } from '../../hooks/useAccessRequests'

// RIC-78: pagina de solicitacao de acesso ESCOPADA pela area (/workflow/{slug}).
// A area vem do slug da URL; o solicitante nunca escolhe a area manualmente.

interface SuccessData {
  firstName: string
  email: string
}

export function AreaRequestAccess() {
  const { slug } = useParams<{ slug: string }>()
  const { tweaks, setTweak } = useTweaks()
  const area = useResolveArea(slug)
  const createRequest = useCreateAccessRequest()

  const [nome, setNome] = useState('')
  const [email, setEmail] = useState('')
  const [justificativa, setJustificativa] = useState('')
  const [error, setError] = useState<string | null>(null)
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
    try {
      const res = await createRequest.mutateAsync({
        slug: slug ?? '',
        email: mail,
        displayName,
        justification: justificativa.trim() || undefined,
      })
      setSuccess({
        firstName: res.displayName.split(/\s+/)[0] || res.displayName,
        email: res.email,
      })
    } catch (err) {
      if (axios.isAxiosError(err) && err.response?.status === 409) {
        setError('Voce ja tem acesso ou ja existe uma solicitacao pendente para esta area.')
      } else if (axios.isAxiosError(err) && err.response?.status === 400) {
        setError((err.response.data as { message?: string })?.message ?? 'Verifique os dados informados.')
      } else {
        setError('Nao foi possivel enviar a solicitacao. Tente novamente.')
      }
    }
  }

  return (
    <div className={`login-screen${light ? ' theme-light' : ''}`}>
      <AuthThemeSwitch dark={tweaks.dark} onDark={(v) => setTweak('dark', v)} />

      <aside className="login-brand">
        <div className="login-grid-bg" />
        <div className="lb-lockup">
          <AuthMark size={36} gradId="area-mark-brand" />
          <div className="lb-words">
            <b>Multi <span className="light">Agentes</span></b>
            <small>ORCHESTRATOR</small>
          </div>
        </div>

        <div className="lb-hero">
          {area.isLoading ? (
            <span className="lb-kicker">
              <i className="fa-solid fa-circle-notch fa-spin" /> Carregando area…
            </span>
          ) : area.isError ? (
            <>
              <span className="lb-kicker">
                <i className="fa-solid fa-triangle-exclamation" /> Area nao encontrada
              </span>
              <h1>Este link nao corresponde a uma <em>area valida</em></h1>
              <p>Confira o endereco ou peca o link correto ao seu administrador.</p>
            </>
          ) : (
            <>
              <span className="lb-kicker">
                <i className="fa-solid fa-user-plus" /> Solicitacao de acesso
              </span>
              <h1>Peca acesso a <em>{area.data?.name}</em></h1>
              <p>{area.data?.description}</p>
            </>
          )}
        </div>

        <div className="lb-foot">
          <span>TOTVS Tecnologia</span>
          <span className="sep" />
          <span>© 2026 Multi Agentes</span>
        </div>
      </aside>

      <main className="login-form-wrap">
        <div className={`login-card${success ? ' req-success' : ''}`}>
          {!success && (
            <Link to="/login" className="lf-back">
              <i className="fa-solid fa-arrow-left" /> Voltar para o login
            </Link>
          )}

          {area.isError ? (
            <div className="lf-head">
              <h2>Link invalido</h2>
              <p>Nao foi possivel abrir esta area. Peca o link ao seu administrador.</p>
            </div>
          ) : success ? (
            <div className="lf-success">
              <div className="lf-success-ic"><i className="fa-solid fa-check" /></div>
              <h2>Solicitacao enviada!</h2>
              <p>Recebemos seu pedido de acesso a <b>{area.data?.name}</b>, <span className="em">{success.firstName}</span>.</p>
              <div className="lf-success-next">
                <div className="t">Proximos passos</div>
                <div className="r"><i className="fa-solid fa-user-shield" /> Um administrador da area ira avaliar sua solicitacao.</div>
                <div className="r"><i className="fa-solid fa-envelope-circle-check" /> Voce recebera um e-mail em <b style={{ marginLeft: 4 }}>{success.email}</b>.</div>
              </div>
              <Link to="/login" className="lf-submit" style={{ textDecoration: 'none' }}>
                <i className="fa-solid fa-arrow-left" /> Voltar para o login
              </Link>
            </div>
          ) : (
            <form onSubmit={onSubmit} noValidate>
              <div className="lf-head">
                <h2>Solicitar acesso{area.data ? ` — ${area.data.name}` : ''}</h2>
                <p>O administrador da area recebera sua solicitacao.</p>
              </div>

              {error && (
                <div className="lf-error">
                  <i className="fa-solid fa-circle-exclamation" /> <span>{error}</span>
                </div>
              )}

              <div className="lf-fld">
                <label htmlFor="nome">Nome completo <span className="req">*</span></label>
                <div className="lf-input">
                  <i className="fa-solid fa-user" />
                  <PoInput id="nome" type="text" placeholder="Seu nome" autoComplete="name"
                    value={nome} onChange={(e) => setNome(e.target.value)} required />
                </div>
              </div>

              <div className="lf-fld">
                <label htmlFor="email">E-mail corporativo <span className="req">*</span></label>
                <div className="lf-input">
                  <i className="fa-solid fa-envelope" />
                  <PoInput id="email" type="email" placeholder="nome@totvs.com.br" autoComplete="email"
                    value={email} onChange={(e) => setEmail(e.target.value)} required />
                </div>
              </div>

              <div className="lf-fld">
                <label htmlFor="just">Justificativa <small>(opcional)</small></label>
                <div className="lf-input">
                  <i className="fa-solid fa-comment" />
                  <PoInput id="just" type="text" placeholder="Por que voce precisa de acesso?"
                    value={justificativa} onChange={(e) => setJustificativa(e.target.value)} />
                </div>
              </div>

              <PoButton type="submit" className="lf-submit" disabled={createRequest.isPending || area.isLoading}>
                {createRequest.isPending
                  ? (<><i className="fa-solid fa-circle-notch fa-spin" /> Enviando…</>)
                  : (<>Enviar solicitacao <i className="fa-solid fa-paper-plane" /></>)}
              </PoButton>

              <div className="lf-foot">Ja tem acesso? <Link to="/login">Entrar</Link></div>
            </form>
          )}
        </div>
      </main>
    </div>
  )
}
