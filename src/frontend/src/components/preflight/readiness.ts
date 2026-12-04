import { createContext, useContext } from 'react'

export interface ReadinessValue {
  /** Gate 2 ativo: usuario nao isento e sem LLM funcional -> menus travados. */
  locked: boolean
}

/**
 * Contexto de prontidao, provido pelo ReadinessGate. Fica fora do arquivo do componente porque
 * o Fast Refresh do Vite so troca a quente modulo que exporta apenas componentes: com o hook
 * junto, toda edicao que chegava ali recarregava o modulo inteiro ("useReadiness export is
 * incompatible").
 */
export const ReadinessContext = createContext<ReadinessValue>({ locked: false })

/** Estado de prontidao para Sidebar e guard de rota. */
export function useReadiness(): ReadinessValue {
  return useContext(ReadinessContext)
}
