// RBAC no frontend (RIC-186). A POLITICA vem do backend: `GET /api/users/me`
// devolve `allowedAreas` (null = perfil nao restrito, ve tudo) e `isAdministrator`,
// resolvidos da fonte unica RbacAreaPolicy — nada de matriz nem codes de perfil
// duplicados no cliente. Aqui fica apenas o mapeamento de APRESENTACAO
// (area -> rota/menu), que e inerente ao frontend.
import type { UserDto } from '../types/api'

/** Ids de menu que existem so no frontend e acompanham qualquer perfil. */
const ALWAYS_VISIBLE_MENU_IDS = ['help']

/** Mapeamento de apresentacao area -> prefixos de rota (dashboard = '/'). */
const AREA_ROUTE_PREFIXES: Record<string, string[]> = {
  // O detalhe da execucao (/executions/:id) e o acompanhamento ao vivo
  // (/activities/:id/live) sao drill-down da propria atividade: quem enxerga
  // Atividades enxerga os dois. Sem o prefixo /executions o RequireRole
  // redirecionava o perfil restrito para o Painel ao clicar em "Ver detalhes".
  activities: ['/activities', '/executions'],
  spec_assistant: ['/spec_assistant'],
  knowledge_qa: ['/knowledge_qa'],
  // O sincronizador de catalogos entra junto da Configuracao pessoal: sincronizar
  // deixou de ser operacao de Administrador (o escopo do run ja limita o alcance ao
  // projeto do usuario), e o cartao de Sincronizacao da Configuracao pessoal aponta
  // para ca. Sem este prefixo o RequireRole mandava o perfil restrito para o Painel.
  // A tela virou a aba Catalogo de /sync; /settings/catalog-sync segue so como redirect.
  settings_personal: ['/settings/personal', '/sync', '/settings/catalog-sync'],
  squads: ['/squads'],
  // Sem este prefixo o RequireRole devolve o perfil restrito para o Painel ao
  // abrir /painel/jira direto pela URL ou por link salvo.
  painel_jira: ['/painel/jira'],
  // Scripts de banco: entre os perfis restritos, so o Desenvolvedor recebe a area.
  db_scripts: ['/db_scripts'],
}

/** Perfil restrito = o backend enviou uma allow-list de areas. */
export function isRestricted(user: UserDto | null | undefined): boolean {
  return user?.allowedAreas != null
}

/** Ids de menu permitidos, ou null quando NAO restrito (ve tudo). */
export function allowedMenuIds(user: UserDto | null | undefined): ReadonlySet<string> | null {
  if (user?.allowedAreas == null) return null
  return new Set([...user.allowedAreas, ...ALWAYS_VISIBLE_MENU_IDS])
}

/** Rota permitida para o usuario (guard). Perfil nao restrito -> sempre true. */
export function isRouteAllowed(user: UserDto | null | undefined, pathname: string): boolean {
  const areas = user?.allowedAreas
  if (areas == null) return true
  // O manual (/help) acompanha qualquer perfil, como o item de menu.
  if (pathname === '/help' || pathname.startsWith('/help/')) return true
  if (pathname === '/') return areas.includes('dashboard')
  return areas.some((area) =>
    (AREA_ROUTE_PREFIXES[area] ?? []).some((p) => pathname === p || pathname.startsWith(p + '/')),
  )
}
