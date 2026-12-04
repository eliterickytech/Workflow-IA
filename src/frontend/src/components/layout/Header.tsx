import { PoButton, PoInput, PoButtonGroup, PoBadge } from '../po/Controls'
// Header.tsx — navbar topo (60px). Portado de
// .ai/_shared/templates/portal-admin/portal/Header.jsx (mock de notificacoes mantido).
import { useEffect, useRef, useState } from 'react'
import type { ReactNode, MouseEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../../lib/auth'
import { useAppConfig } from '../../hooks/useAppConfig'
import {
  useNotifications,
  useNotificationsRealtime,
  useMarkNotificationRead,
  useMarkAllNotificationsRead,
} from '../../hooks/useNotifications'
import { envInfo } from '../../lib/appEnv'
import { useLlmCliStatus } from '../../hooks/useLlmProviders'
import { BrandMark } from '../brand/BrandMark'
import { ChangeMyPasswordModal } from './ChangeMyPasswordModal'
import type { LlmProviderCliStatusDto, NotificationCategory } from '../../types/api'

function BrandLockup() {
  return (
    <div className="brand-lockup" aria-label="Multi Agentes Orchestrator">
      <BrandMark size={30} gradId="hdr-brand" />
      <div className="brand-words">
        <b>
          Multi <span className="light">Agentes</span>
        </b>
        <small>ORCHESTRATOR</small>
      </div>
    </div>
  )
}

function HeaderDropdown({ open, children, width = 300 }: { open: boolean; children: ReactNode; width?: number }) {
  if (!open) return null
  return (
    <div className="hdr-dd" style={{ width }}>
      {children}
    </div>
  )
}

const NOTIF_VISUAL: Record<NotificationCategory, [string, string]> = {
  Success: ['fa-circle-check', 'var(--st-done)'],
  Error: ['fa-circle-xmark', 'var(--st-failed)'],
  Warning: ['fa-triangle-exclamation', 'var(--st-retry)'],
  Info: ['fa-circle-info', 'var(--st-running)'],
}

type LlmSemaphore = 'ready' | 'down' | 'unknown' | 'none'

const LLM_DOT: Record<LlmSemaphore, string> = {
  ready: 'var(--st-done)',
  down: 'var(--st-failed)',
  unknown: 'var(--st-retry)',
  none: 'var(--fg3)',
}

/**
 * Semaforo da LLM padrao a partir do snapshot. Tri-state de proposito, igual ao contrato do
 * probe no backend: so pinta VERMELHO com veredito negativo (CLI ausente ou sessao verificada
 * como nao autenticada). "Nao verificavel" — o copilot guarda o token no credential store do
 * Windows e nao expoe status — e ambar, nao queda: pintar vermelho ali acusava conexao caida
 * numa CLI que estava respondendo. Chave de API dispensa a CLI (mesma precedencia do
 * LlmChannelPolicy no backend).
 */
function llmSemaphore(row: LlmProviderCliStatusDto | undefined): LlmSemaphore {
  if (!row) return 'none'
  if (row.hasApiToken) return 'ready'
  if (!row.installed || row.authenticated === false) return 'down'
  return row.authenticated === true ? 'ready' : 'unknown'
}

function llmTooltip(state: LlmSemaphore, name?: string): string {
  switch (state) {
    case 'ready':
      return `LLM padrão pronta: ${name}`
    case 'down':
      return `LLM padrão (${name}) indisponível — clique para configurar`
    case 'unknown':
      return `LLM padrão (${name}) não verificável desta máquina — teste a conexão em Configuração pessoal`
    default:
      return 'Nenhuma LLM padrão — clique para configurar'
  }
}

function timeAgo(iso: string): string {
  const diff = Date.now() - new Date(iso).getTime()
  if (Number.isNaN(diff)) return ''
  const min = Math.floor(diff / 60_000)
  if (min < 1) return 'agora'
  if (min < 60) return `há ${min} min`
  const h = Math.floor(min / 60)
  if (h < 24) return `há ${h} h`
  return `há ${Math.floor(h / 24)} d`
}

export function Header({ onToggleSidebar, dark, onToggleTheme }: { onToggleSidebar: () => void; dark: boolean; onToggleTheme: () => void }) {
  const [search, setSearch] = useState('')
  const searchRef = useRef<HTMLInputElement>(null)
  const [dd, setDd] = useState<string | null>(null)
  const [pwdOpen, setPwdOpen] = useState(false)
  const { user, logout } = useAuth()
  const { data: config } = useAppConfig()
  const { data: notifData } = useNotifications()
  const markRead = useMarkNotificationRead()
  const markAll = useMarkAllNotificationsRead()
  useNotificationsRealtime()
  const notifs = notifData?.items ?? []
  const unreadCount = notifData?.unreadCount ?? 0
  const env = envInfo(config?.environment)
  const { data: cliStatus } = useLlmCliStatus()
  const defaultLlm = cliStatus?.find((r) => r.isDefault)
  const llmState = llmSemaphore(defaultLlm)
  const llmDotColor = LLM_DOT[llmState]
  const llmTitle = llmTooltip(llmState, defaultLlm?.displayName)
  const navigate = useNavigate()
  const toggle = (k: string) => setDd(dd === k ? null : k)
  const close = () => setDd(null)

  useEffect(() => {
    const keydown = (event: KeyboardEvent) => {
      const target = event.target as HTMLElement
      if (event.key === '/' && !target.closest('input,textarea,select,[contenteditable="true"],[aria-modal="true"]')) { event.preventDefault(); searchRef.current?.focus() }
      if (event.key === 'Escape') setDd(null)
    }
    const pointer = (event: PointerEvent) => { if (!(event.target as HTMLElement).closest('.has-dd')) setDd(null) }
    document.addEventListener('keydown', keydown)
    document.addEventListener('pointerdown', pointer)
    return () => { document.removeEventListener('keydown', keydown); document.removeEventListener('pointerdown', pointer) }
  }, [])

  const initials = (user?.displayName ?? 'RP')
    .split(' ')
    .map((p) => p[0])
    .slice(0, 2)
    .join('')
    .toUpperCase()

  return (
    <>
    <div
      className="rt-header"
      onClick={(e: MouseEvent) => {
        if (!(e.target as HTMLElement).closest('.has-dd')) close()
      }}
    >
      <div className="rt-brand">
        <BrandLockup />
      </div>

      <PoButton className="hdr-btn hdr-toggle" onClick={onToggleSidebar} aria-label="Alternar menu lateral">
        <i className="fa-solid fa-bars"></i>
      </PoButton>

      <form className="hdr-search" onSubmit={(e) => { e.preventDefault(); navigate(`/activities?q=${encodeURIComponent(search.trim())}`) }}>
        <i className="fa-solid fa-magnifying-glass"></i>
        <PoInput ref={searchRef} type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Buscar ISSUE ou atividade…" aria-label="Busca global" />
        <kbd className="hdr-kbd">/</kbd>
      </form>

      <div className="hdr-spacer"></div>

      {config?.projectName && (
        <div className="hdr-env" title="Projeto ativo">
          <i className="fa-solid fa-layer-group u-fs-9"></i> {config.projectName}
        </div>
      )}
      <div
        className="hdr-env u-pointer"
        title={llmTitle}
        onClick={() => navigate('/settings/personal')}
      >
        <i className="fa-solid fa-circle u-fs-7" style={{ color: llmDotColor }}></i> {env.label}
      </div>

      <PoButtonGroup className="hdr-theme" role="group" aria-label="Tema">
        <PoButton
          className={`hdr-theme-btn${!dark ? ' active' : ''}`}
          onClick={() => {
            if (dark) onToggleTheme()
          }}
          title="Tema claro"
          aria-label="Tema claro"
          aria-pressed={!dark}
        >
          <i className="fa-solid fa-sun"></i>
        </PoButton>
        <PoButton
          className={`hdr-theme-btn${dark ? ' active' : ''}`}
          onClick={() => {
            if (!dark) onToggleTheme()
          }}
          title="Tema escuro"
          aria-label="Tema escuro"
          aria-pressed={dark}
        >
          <i className="fa-solid fa-moon"></i>
        </PoButton>
      </PoButtonGroup>

      <div className="hdr-item has-dd">
        <PoButton className="hdr-btn" onClick={() => toggle('notif')} aria-label="Notificações">
          <i className="fa-regular fa-bell"></i>
          {unreadCount > 0 && <PoBadge className="hdr-badge" max={99}>{unreadCount}</PoBadge>}
        </PoButton>
        <HeaderDropdown open={dd === 'notif'}>
          <div className="dd-head">
            Notificações
            {unreadCount > 0 && (
              <span className="dd-tag">
                {unreadCount} nova{unreadCount > 1 ? 's' : ''}
              </span>
            )}
          </div>
          {notifs.length === 0 && <div className="dd-row">Sem notificações.</div>}
          {notifs.map((n) => {
            const [ic, c] = NOTIF_VISUAL[n.category] ?? NOTIF_VISUAL.Info
            return (
              <a
                className="dd-row"
                key={n.id}
                style={{ opacity: n.isRead ? 0.6 : 1, cursor: 'pointer' }}
                title={n.actionRoute ? 'Abrir' : undefined}
                onClick={() => {
                  if (!n.isRead) markRead.mutate(n.id)
                  if (n.actionRoute) {
                    setDd(null)
                    navigate(n.actionRoute)
                  }
                }}
              >
                <span className="dd-ic" style={{ background: c }}>
                  <i className={`fa-solid ${ic}`}></i>
                </span>
                <span className="dd-txt">
                  <b>{n.title}</b>
                  <small>{n.content}</small>
                  <small>{timeAgo(n.createdAt)}</small>
                </span>
              </a>
            )
          })}
          {unreadCount > 0 && (
            <a className="dd-foot" style={{ cursor: 'pointer' }} onClick={() => markAll.mutate()}>
              Marcar todas como lidas <i className="fa-solid fa-check-double"></i>
            </a>
          )}
        </HeaderDropdown>
      </div>

      <div className="hdr-item has-dd">
        <PoButton className="hdr-btn hdr-user" onClick={() => toggle('user')} aria-label="Menu do usuário">
          <span className="hdr-avatar">{initials}</span>
          <span className="hdr-uname">{user?.displayName ?? 'Usuário'}</span>
          <i className="fa-solid fa-chevron-down u-fs-9"></i>
        </PoButton>
        <HeaderDropdown open={dd === 'user'} width={210}>
          <div className="dd-userhead">
            <span className="hdr-avatar u-sq-36">
              {initials}
            </span>
            <div>
              <b>{user?.displayName ?? 'Usuário'}</b>
              <small>
                {user?.email ?? ''} · {user?.roles?.[0]?.name ?? ''}
              </small>
            </div>
          </div>
          <div className="dd-sep"></div>
          <a className="dd-link" onClick={() => { navigate('/settings/personal'); close() }}>
            <i className="fa-regular fa-user"></i> Meu perfil
          </a>
          <a className="dd-link" onClick={() => { navigate('/settings/personal'); close() }}>
            <i className="fa-solid fa-sliders"></i> Configuração
            {user?.needsConfiguration && <span className="dd-tag" style={{ marginLeft: 'auto' }}>pendente</span>}
          </a>
          <a className="dd-link" onClick={() => { setPwdOpen(true); close() }}>
            <i className="fa-solid fa-key"></i> Alterar senha
          </a>
          <a className="dd-link" onClick={() => { navigate('/settings/personal'); close() }}>
            <i className="fa-solid fa-language"></i> Idioma · pt-BR
          </a>
          <div className="dd-sep"></div>
          <a className="dd-link" onClick={logout}>
            <i className="fa-solid fa-right-from-bracket"></i> Sair
          </a>
        </HeaderDropdown>
      </div>
    </div>
    {pwdOpen && <ChangeMyPasswordModal onClose={() => setPwdOpen(false)} />}
    </>
  )
}
