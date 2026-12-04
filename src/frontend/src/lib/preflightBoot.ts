import axios from 'axios'
import type { BasePreflightDto } from '../types/api'

const baseURL = import.meta.env.VITE_API_BASE_URL ?? ''

/**
 * Fase 0 pre-login: consulta a base runtime (.NET SDK, Node, WebView2) SEM o
 * interceptor global de 401. No desktop empacotado o endpoint responde 200 (a Fase 0
 * precede o login); fora dele responde 401 e este helper devolve null, fazendo o gate
 * seguir direto para o login sem redirecionar nem limpar sessao.
 */
export async function fetchBasePreflightAnonymous(): Promise<BasePreflightDto | null> {
  try {
    const res = await axios.get<BasePreflightDto>(`${baseURL}/api/preflight`)
    return res.data
  } catch {
    return null
  }
}
