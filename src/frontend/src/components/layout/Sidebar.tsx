import { PoInput, PoButton, PoBadge } from '../po/Controls'
// Sidebar.tsx — nav lateral fixa (dark). "Configurações" tem submenu (pessoal /
// sistema). Enquanto a configuração PESSOAL estiver incompleta
// (user.needsConfiguration), todos os demais itens ficam DESABILITADOS — o
// usuário é obrigado a concluir o onboarding antes de usar o resto.
import { useState } from 'react'
import { useNavigate, useLocation } from 'react-router-dom'
import { useAuth } from '../../lib/auth'
import { useMyProjects } from '../../hooks/useActivities'
import { allowedMenuIds } from '../../lib/rbac'
import { useReadiness } from '../preflight/readiness'
import { BUILT, MENU, pathFor, type MenuEntry } from './menu'
import { normalized } from '../po/content'

// RBAC (RIC-15): filtra o MENU pelas ids permitidas ao perfil (null = ve tudo).
// Itens com submenu (Configuracoes) mantem so os filhos permitidos; secoes que
// ficam sem item visivel sao removidas.
function visibleMenu(allowed: ReadonlySet<string> | null): MenuEntry[] {
  if (!allowed) return MENU
  const filtered: MenuEntry[] = []
  for (const m of MENU) {
    if ('sec' in m) { filtered.push(m); continue }
    if ('children' in m && m.children) {
      const kids = m.children.filter((c) => allowed.has(c.area ?? c.id))
      if (kids.length) filtered.push({ ...m, children: kids })
      continue
    }
    if (allowed.has(m.id)) filtered.push(m)
  }
  return dropEmptySections(filtered)
}

function dropEmptySections(entries: MenuEntry[]): MenuEntry[] {
  // Mantem uma secao apenas se a entrada seguinte existe e NAO e outra secao.
  return entries.filter((e, i) => {
    if (!('sec' in e)) return true
    const next = entries[i + 1]
    return next !== undefined && !('sec' in next)
  })
}

const GATED_HINT = 'Conclua a configuração pessoal primeiro'

export function Sidebar({ minified, onToggleMin }: { minified: boolean; onToggleMin: () => void }) {
  const [search, setSearch] = useState('')
  const navigate = useNavigate()
  const location = useLocation()
  const { user } = useAuth()
  const { locked } = useReadiness()
  const { data: myProjects } = useMyProjects()
  // "1 projeto por vez" (RIC-87): o projeto ATIVO carregado (por ora, o primeiro
  // dos vinculos do usuario) aparece no header; o seletor multi-projeto vem depois.
  const activeProject = myProjects?.[0]?.projectName ?? 'Projeto'
  // Submenus abertos por id. Antes era um booleano exclusivo de "Configurações";
  // com "Painel" passaram a ser dois, e cada um guarda o proprio estado.
  const [openMenus, setOpenMenus] = useState<Record<string, boolean>>({
    settings: true,
    painel: true,
  })
  const toggleMenu = (id: string) => setOpenMenus((o) => ({ ...o, [id]: !o[id] }))
  const follow = (path: string) => {
    navigate(path)
    if (window.matchMedia('(max-width: 640px)').matches) onToggleMin()
  }

  // Enquanto a config pessoal nao estiver completa, OU o usuario estiver travado por
  // falta de LLM funcional (Gate 2, RIC-157), so a "Configuracao pessoal" fica clicavel;
  // todo o resto (inclusive a config de sistema) fica travado.
  const gated = !!user?.needsConfiguration || locked
  // RBAC (RIC-15): Dev/QA veem so os 5 itens permitidos; demais perfis veem tudo.
  const availableMenu = visibleMenu(allowedMenuIds(user))
  const menu = !search.trim() ? availableMenu : dropEmptySections(availableMenu.flatMap((entry): MenuEntry[] => {
    if ('sec' in entry) return [entry]
    if (normalized(entry.label).includes(normalized(search))) return [entry]
    if (entry.children) { const children = entry.children.filter(child => normalized(child.label).includes(normalized(search))); return children.length ? [{ ...entry, children }] : [] }
    return []
  }))

  const path = location.pathname
  const activeId =
    path === '/' ? 'dashboard'
      : path.startsWith('/sync') ? 'sync'
        : path.startsWith('/settings/personal') ? 'settings_personal'
          : path.startsWith('/settings/system') ? 'settings_system'
          : path.startsWith('/painel/jira') ? 'painel_jira'
          : path.startsWith('/help') ? 'help'
            : path.slice(1)

  const initials = (user?.displayName ?? 'RP')
    .split(' ')
    .map((p) => p[0])
    .slice(0, 2)
    .join('')
    .toUpperCase()

  return (
    <div className={`rt-sidebar${minified ? ' is-min' : ''}`}>
      <div className="sb-scroll">
        <div className="sb-profile">
          <div className="sb-prof-inner">
            <span className="sb-avatar">{initials}</span>
            <div className="sb-prof-meta">
              <b>{user?.displayName ?? 'Usuário'}</b>
              <small>{user?.roles?.[0]?.name ?? 'IA Engineer'}</small>
              <div className="sb-prof-stats">
                <span>
                  <i className="fa-solid fa-circle u-fs-7 u-t-done"></i> Online · {activeProject}
                </span>
              </div>
            </div>
          </div>
        </div>

        <div className="sb-search">
          <i className="fa-solid fa-magnifying-glass"></i>
          <PoInput type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Buscar no menu…" aria-label="Buscar no menu" />
        </div>

        <nav className="sb-menu" aria-label="Navegação principal">
          {menu.map((m, i) => {
            if ('sec' in m)
              return (
                <div className="sb-sec" key={i}>
                  {m.sec}
                </div>
              )

            // ── Item com submenu (Configurações, Painel) ──
            if ('children' in m && m.children) {
              const open = search.trim() ? true : openMenus[m.id] ?? true
              const groupActive = m.children.some((c) => c.id === activeId)
              return (
                <div key={i}>
                  <PoButton
                    type="button"
                    className={`sb-item${groupActive ? ' active' : ''}`}
                    aria-expanded={open}
                    aria-label={m.label}
                    onClick={() => toggleMenu(m.id)}
                    title={m.label}
                  >
                    <i className={`fa-solid ${m.icon} sb-lead`}></i>
                    <span className="sb-label">{m.label}</span>
                    <i className={`fa-solid ${open ? 'fa-chevron-up' : 'fa-chevron-down'} sb-caret`}></i>
                  </PoButton>
                  {open && m.children.map((c) => {
                    const active = activeId === c.id
                    const disabled = gated && c.id !== 'settings_personal' && c.id !== 'sync'
                    return (
                      <a
                        key={c.id}
                        className={`sb-item sb-subitem${active ? ' active' : ''}${disabled ? ' is-disabled' : ''}`}
                        href={disabled ? undefined : c.path}
                        aria-label={c.label}
                        onClick={disabled ? undefined : (event) => { event.preventDefault(); follow(c.path) }}
                        title={disabled ? GATED_HINT : c.label}
                        aria-current={active ? 'page' : undefined}
                        aria-disabled={disabled}
                      >
                        <i className={`fa-solid ${disabled ? 'fa-lock' : 'fa-angle-right'} sb-lead`}></i>
                        <span className="sb-label">{c.label}</span>
                      </a>
                    )
                  })}
                </div>
              )
            }

            // ── Link estatico externo ao SPA (ex.: Manual em /help): abre em nova aba,
            //    sempre acessivel (nao depende de onboarding nem de rota React) ──
            if (m.href) {
              return (
                <a
                  key={i}
                  className="sb-item"
                  href={m.href}
                  aria-label={m.label}
                  target="_blank"
                  rel="noreferrer"
                  title={m.label}
                >
                  <i className={`fa-solid ${m.icon} sb-lead`}></i>
                  <span className="sb-label">{m.label}</span>
                </a>
              )
            }

            // ── Item normal (travado enquanto o onboarding nao terminar) ──
            const active = activeId === m.id
            // O manual nunca trava: e nele que o usuario descobre como concluir a configuracao.
            const itemGated = gated && m.id !== 'help'
            const built = BUILT.has(m.id)
            return (
              <a
                key={i}
                className={`sb-item${active ? ' active' : ''}${itemGated ? ' is-disabled' : ''}`}
                href={itemGated ? undefined : pathFor(m.id)}
                aria-label={m.label}
                onClick={itemGated ? undefined : (event) => { event.preventDefault(); follow(pathFor(m.id)) }}
                title={itemGated ? GATED_HINT : m.label + (built ? '' : ' (em breve)')}
                aria-current={active ? 'page' : undefined}
                aria-disabled={itemGated}
              >
                <i className={`fa-solid ${itemGated ? 'fa-lock' : m.icon} sb-lead`}></i>
                <span className="sb-label">{m.label}</span>
                {m.badge && (
                  <PoBadge className="sb-badge" style={{ background: m.badge.c }}>
                    {m.badge.t}
                  </PoBadge>
                )}
                {m.tag && (
                  <PoBadge className="sb-tag" style={{ background: m.tag.c }}>
                    {m.tag.t}
                  </PoBadge>
                )}
              </a>
            )
          })}
        </nav>

        <PoButton type="button" className="sb-minify" onClick={onToggleMin} aria-label={minified ? 'Expandir menu' : 'Recolher menu'}>
          <i className={`fa-solid ${minified ? 'fa-angles-right' : 'fa-angles-left'}`} aria-hidden="true"></i>
          <span className="sb-label">{minified ? 'Expandir menu' : 'Recolher menu'}</span>
        </PoButton>
      </div>
    </div>
  )
}
