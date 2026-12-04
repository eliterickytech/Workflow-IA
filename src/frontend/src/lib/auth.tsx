import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { api } from './api'
import { getToken, setToken } from './token'
import type { LoginResponse, UserDto } from '../types/api'

interface AuthContextValue {
  user: UserDto | null
  isAuthenticated: boolean
  /** True quando o usuario logado tem poderes de admin na UI: o backend resolve o
   * perfil e envia `isAdministrator` no DTO (RIC-186), OU e Administrador Global
   * (RIC-86) — espelha a claim role "admin" emitida no login para os dois casos. */
  isAdmin: boolean
  /** True quando o usuario e Administrador Global (RIC-97): unico perfil que
   * pode editar/excluir blocos do template compartilhado dos agentes. */
  isGlobalAdmin: boolean
  loading: boolean
  login: (email: string, password: string) => Promise<void>
  loginWithGoogle: (idToken: string) => Promise<void>
  logout: () => void
  /** Re-busca /api/users/me e atualiza o usuario do contexto (ex.: apos concluir
   * o wizard de configuracao, para limpar o sinal de pendencia). */
  refreshUser: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserDto | null>(null)
  const [loading, setLoading] = useState<boolean>(!!getToken())

  // Restaura a sessao a partir de um token persistido.
  useEffect(() => {
    if (!getToken()) {
      setLoading(false)
      return
    }
    let active = true
    api
      .get<UserDto>('/api/users/me')
      .then((res) => {
        if (active) setUser(res.data)
      })
      .catch(() => {
        setToken(null)
        if (active) setUser(null)
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [])

  const login = useCallback(async (email: string, password: string) => {
    const res = await api.post<LoginResponse>('/api/auth/login', { email, password })
    setToken(res.data.token)
    setUser(res.data.user)
  }, [])

  // Login com Google: troca o ID token por um JWT do orquestrador. Em conta nova
  // (JIT) o backend responde 403 PendingActivation — a tela de Login trata isso.
  const loginWithGoogle = useCallback(async (idToken: string) => {
    const res = await api.post<LoginResponse>('/api/auth/google', { idToken })
    setToken(res.data.token)
    setUser(res.data.user)
  }, [])

  const logout = useCallback(() => {
    setToken(null)
    setUser(null)
    window.location.assign('/login')
  }, [])

  const refreshUser = useCallback(async () => {
    if (!getToken()) return
    try {
      const res = await api.get<UserDto>('/api/users/me')
      setUser(res.data)
    } catch {
      /* interceptor 401 cuida da sessao; demais erros mantem o usuario atual */
    }
  }, [])

  const isGlobalAdmin = user?.isGlobalAdmin ?? false
  const isAdmin = useMemo(() => (user?.isAdministrator ?? false) || isGlobalAdmin, [user, isGlobalAdmin])

  const value = useMemo<AuthContextValue>(
    () => ({ user, isAuthenticated: !!user, isAdmin, isGlobalAdmin, loading, login, loginWithGoogle, logout, refreshUser }),
    [user, isAdmin, isGlobalAdmin, loading, login, loginWithGoogle, logout, refreshUser],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth deve ser usado dentro de <AuthProvider>')
  return ctx
}
