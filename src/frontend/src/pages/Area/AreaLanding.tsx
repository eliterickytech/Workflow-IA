import { Link } from 'react-router-dom'
import { useTweaks } from '../../hooks/useTweaks'
import { AuthMark, AuthThemeSwitch } from '../../components/auth/AuthChrome'

// RIC-78: landing NEUTRA da raiz publica (/workflow sem slug). Nao revela quais
// areas existem (anti-enumeracao): oferece login e orienta a pedir o link da area.

export function AreaLanding() {
  const { tweaks, setTweak } = useTweaks()
  const light = !tweaks.dark

  return (
    <div className={`login-screen${light ? ' theme-light' : ''}`}>
      <AuthThemeSwitch dark={tweaks.dark} onDark={(v) => setTweak('dark', v)} />

      <aside className="login-brand">
        <div className="login-grid-bg" />
        <div className="lb-lockup">
          <AuthMark size={36} gradId="landing-mark-brand" />
          <div className="lb-words">
            <b>Multi <span className="light">Agentes</span></b>
            <small>ORCHESTRATOR</small>
          </div>
        </div>
        <div className="lb-hero">
          <span className="lb-kicker"><i className="fa-solid fa-diagram-project" /> Portal do orquestrador</span>
          <h1>Acesse a sua <em>area</em></h1>
          <p>Cada area tem o seu proprio endereco. Peca o link ao administrador da sua area para solicitar acesso.</p>
        </div>
        <div className="lb-foot">
          <span>TOTVS Tecnologia</span>
          <span className="sep" />
          <span>© 2026 Multi Agentes</span>
        </div>
      </aside>

      <main className="login-form-wrap">
        <div className="login-card">
          <div className="lf-mark">
            <AuthMark size={34} gradId="landing-mark-mobile" />
            <div>
              <b>Multi <span className="light">Agentes</span></b>
              <small>ORCHESTRATOR</small>
            </div>
          </div>
          <div className="lf-head">
            <h2>Bem-vindo</h2>
            <p>Se voce ja tem conta, entre. Para solicitar acesso, use o link da sua area.</p>
          </div>
          <Link to="/login" className="lf-submit" style={{ textDecoration: 'none' }}>
            Entrar <i className="fa-solid fa-arrow-right" />
          </Link>
          <div className="lf-foot">
            Nao tem o link da sua area? Fale com o seu administrador.
          </div>
        </div>
      </main>
    </div>
  )
}
