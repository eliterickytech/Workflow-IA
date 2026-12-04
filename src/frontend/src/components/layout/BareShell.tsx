// BareShell.tsx — chrome do portal SEM sidebar (RIC-199): aplica o mesmo wrapper
// .rt-app (tema claro/escuro, tokens, densidade) e o Header do AppShell para telas
// de gate que renderizam fora do shell completo (ex.: /sync). Sem isto a tela sai
// crua: theme-dark e as vars CSS vivem no escopo do .rt-app.
import type { CSSProperties, ReactNode } from 'react'
import { Header } from './Header'
import { useTweaks, PRIMARY_PRESETS } from '../../hooks/useTweaks'
import { ChromeContext } from '../../lib/chrome'

type CSSVars = CSSProperties & Record<`--${string}`, string | number>

export function BareShell({ children }: { children: ReactNode }) {
  const { tweaks, setTweak } = useTweaks()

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
        className={`rt-app no-sidebar${tweaks.dark ? ' theme-dark' : ''} density-${tweaks.density} wfstyle-${tweaks.wfStyle}`}
        style={rootStyle}
      >
        <Header onToggleSidebar={() => {}} dark={tweaks.dark} onToggleTheme={() => setTweak('dark', !tweaks.dark)} />
        <div className="rt-content">{children}</div>
      </div>
    </ChromeContext.Provider>
  )
}
