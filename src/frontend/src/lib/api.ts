import axios from 'axios'
import { getToken, setToken } from './token'

// Mesma-origem em dev (proxy do Vite encaminha /api ao backend). Em producao,
// definir VITE_API_BASE_URL.
const baseURL = import.meta.env.VITE_API_BASE_URL ?? ''

export const api = axios.create({ baseURL })

api.interceptors.request.use((config) => {
  const token = getToken()
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

/**
 * Extrai a mensagem util de um erro de request (RIC-132, F-02). O backend
 * responde `{ message }` (DomainError/Conflict/NotFound) ou, na validacao,
 * `{ errors: [{ propertyName, errorMessage }] }`. Sem isso os `catch` engoliam
 * o motivo real (ex.: o 409/422 de aprovar um gate fora de estado).
 */
export function apiErrorMessage(error: unknown, fallback = 'Ocorreu um erro inesperado.'): string {
  if (typeof error === 'object' && error !== null && 'response' in error) {
    const data = (error as { response?: { data?: unknown } }).response?.data
    if (typeof data === 'string' && data.trim()) return data
    if (data && typeof data === 'object') {
      const d = data as { message?: unknown; errors?: Array<{ errorMessage?: string }> }
      if (typeof d.message === 'string' && d.message.trim()) return d.message
      if (Array.isArray(d.errors)) {
        const msgs = d.errors.map((e) => e?.errorMessage).filter((m): m is string => !!m)
        if (msgs.length) return msgs.join(' ')
      }
    }
  }
  if (error instanceof Error && error.message) return error.message
  return fallback
}

// 401 -> sessao expirada: limpa token e manda pro login.
api.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error?.response?.status === 401) {
      setToken(null)
      if (!window.location.pathname.startsWith('/login')) {
        window.location.assign('/login')
      }
    }
    return Promise.reject(error)
  },
)
