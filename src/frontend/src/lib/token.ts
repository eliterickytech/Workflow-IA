// Fonte unica do token JWT. Mantido em memoria + localStorage para sobreviver a
// reloads. Nunca logar o token.
const STORAGE_KEY = 'pbo-token'

let current: string | null = localStorage.getItem(STORAGE_KEY)

export function getToken(): string | null {
  return current
}

export function setToken(token: string | null): void {
  current = token
  if (token) localStorage.setItem(STORAGE_KEY, token)
  else localStorage.removeItem(STORAGE_KEY)
}
