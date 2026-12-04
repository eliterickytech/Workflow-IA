import { PoButtonGroup, PoButton } from '../po/Controls'
// Elementos compartilhados entre as telas de autenticacao (Login, Solicitar
// acesso): a marca Multi Agentes e o switch de tema. O switch e CONTROLADO pela
// pagina — a pagina detem um unico useTweaks e aplica a classe .theme-light no
// root — para evitar dessincronizar o estado (useTweaks nao e um store global).
import { BrandMark } from '../brand/BrandMark'

/** Marca Multi Agentes Orchestrator (mesma da fonte unica BrandMark). Recebe um
 * id de gradiente proprio porque pode ser renderizada mais de uma vez na tela. */
export function AuthMark({ size = 36, gradId }: { size?: number; gradId: string }) {
  return <BrandMark size={size} gradId={gradId} />
}

/** Switch de tema claro/escuro. Controlado: a escolha vem/vai para o useTweaks
 * da pagina, entao persiste ao entrar no portal (pbo-tweaks). */
export function AuthThemeSwitch({ dark, onDark }: { dark: boolean; onDark: (dark: boolean) => void }) {
  return (
    <PoButtonGroup className="login-themesw" role="group" aria-label="Tema">
      <PoButton
        type="button"
        className={!dark ? 'active' : ''}
        onClick={() => onDark(false)}
        aria-label="Tema claro"
        title="Tema claro"
      >
        <i className="fa-solid fa-sun" />
      </PoButton>
      <PoButton
        type="button"
        className={dark ? 'active' : ''}
        onClick={() => onDark(true)}
        aria-label="Tema escuro"
        title="Tema escuro"
      >
        <i className="fa-solid fa-moon" />
      </PoButton>
    </PoButtonGroup>
  )
}
