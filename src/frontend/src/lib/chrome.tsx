import { createContext, useContext } from 'react'
import type { Tweaks } from '../hooks/useTweaks'

/** Estado da casca (AppShell) exposto para telas internas — hoje o tema/tweaks.
 *  Permite que a Configuracao pessoal troque o tema de verdade (o estado vive no
 *  AppShell; sem isso, um useTweaks() proprio so escreveria no localStorage). */
export interface ChromeCtx {
  tweaks: Tweaks
  setTweak: <K extends keyof Tweaks>(key: K, value: Tweaks[K]) => void
}

export const ChromeContext = createContext<ChromeCtx | null>(null)

export function useChrome(): ChromeCtx {
  const ctx = useContext(ChromeContext)
  if (!ctx) throw new Error('useChrome deve ser usado dentro do AppShell.')
  return ctx
}
