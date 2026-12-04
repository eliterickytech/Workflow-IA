// menu.ts - dados do menu lateral: entradas, telas ja construidas e rota de cada id.
// Fora do Sidebar.tsx porque o Fast Refresh do Vite so troca a quente modulo que exporta
// apenas componentes; com os dados junto, toda edicao ali recarregava o modulo inteiro.

export type Badge = { t: string; c: string }
// `area`: quando o id do item NAO e o nome da area RBAC. O filtro de permissao
// compara com a area; o id segue servindo para navegacao e destaque do item ativo.
export type SubItem = { id: string; label: string; path: string; area?: string }
export type MenuEntry =
  | { sec: string }
  // href: link estatico externo ao SPA (abre em nova aba, fora das rotas React).
  | { id: string; icon: string; label: string; badge?: Badge; tag?: Badge; children?: SubItem[]; href?: string }

export const MENU: MenuEntry[] = [
  {
    id: 'painel', icon: 'fa-gauge-high', label: 'Painel',
    children: [
      { id: 'dashboard', label: 'Painel Workflow', path: '/' },
      { id: 'painel_jira', label: 'Painel Jira', path: '/painel/jira' },
    ],
  },

  { sec: 'Sistema' },
  {
    id: 'settings', icon: 'fa-gear', label: 'Configurações',
    children: [
      { id: 'settings_personal', label: 'Configuração pessoal', path: '/settings/personal' },
      { id: 'settings_system', label: 'Configuração de sistema', path: '/settings/system' },
      // RIC-264: sincronizar deixou de acontecer sozinho (no boot da API e no login).
      // Sem um item de menu, a unica porta para a tela era o cartao da Configuracao
      // pessoal — e uma acao que agora e a UNICA forma de sincronizar nao pode ficar
      // escondida. Herda a area `settings_personal`: sincronizar e do usuario, no
      // escopo do projeto dele, e nao operacao de Administrador. Uma entrada so: /sync
      // reune a Sincronizacao do Ambiente e o Catalogo (antigo /settings/catalog-sync).
      { id: 'sync', area: 'settings_personal', label: 'Sincronização', path: '/sync' },
    ],
  },

  { sec: 'Principal' },
  { id: 'activities', icon: 'fa-list-check', label: 'Atividades' },

  { sec: 'Orquestração' },
  { id: 'agents', icon: 'fa-robot', label: 'Agentes' },
  { id: 'skills', icon: 'fa-bolt', label: 'Habilidades' },
  { id: 'tools', icon: 'fa-screwdriver-wrench', label: 'Tools' },
  { id: 'workflows', icon: 'fa-sitemap', label: 'Workflows' },
  { id: 'prompt_templates', icon: 'fa-file-lines', label: 'Modelos de Prompt' },
  { id: 'db_scripts', icon: 'fa-database', label: 'Scripts de Banco' },

  { sec: 'Usuários' },
  { id: 'users', icon: 'fa-user', label: 'Usuários' },
  { id: 'access_requests', icon: 'fa-user-clock', label: 'Solicitações de acesso' },
  { id: 'squads', icon: 'fa-users', label: 'Equipes' },
  { id: 'roles', icon: 'fa-user-tag', label: 'Funções' },
  { id: 'workspaces', icon: 'fa-table-columns', label: 'Espaços de Trabalho' },

  { sec: 'Projetos' },
  { id: 'projects', icon: 'fa-folder-open', label: 'Projetos' },
  { id: 'sub_projects', icon: 'fa-code-branch', label: 'Subprojetos' },
  { id: 'technologies', icon: 'fa-layer-group', label: 'Tecnologias' },

  { sec: 'Especificação' },
  { id: 'spec_assistant', icon: 'fa-wand-magic-sparkles', label: 'Refinamento', tag: { t: 'IA', c: 'var(--tt-primary)' } },

  { sec: 'Conhecimento (RAG)' },
  { id: 'knowledge_qa', icon: 'fa-comments', label: 'Pergunte para IA' },
  { id: 'rag_health', icon: 'fa-heart-pulse', label: 'Saúde do Índice' },
  { id: 'rag_documents', icon: 'fa-file-shield', label: 'Documentos RAG' },
  { id: 'rag_folders', icon: 'fa-folder-tree', label: 'Pastas Indexadas' },

  { sec: 'Memória' },
  { id: 'execution_memories', icon: 'fa-lightbulb', label: 'Memórias de Execução' },
  { id: 'solution_patterns', icon: 'fa-shapes', label: 'Padrões de Solução' },
  { id: 'playbooks', icon: 'fa-clipboard-list', label: 'Playbooks' },

  { sec: 'Auditoria' },
  { id: 'audit_logs', icon: 'fa-shield-halved', label: 'Trilha de Auditoria', tag: { t: 'RO', c: 'var(--fg3)' } },
  { id: 'webhooks', icon: 'fa-bezier-curve', label: 'Entregas de Webhook' },

  { sec: 'Integrações' },
  { id: 'mcp_servers', icon: 'fa-plug', label: 'Servidores MCP' },
  { id: 'llm_providers', icon: 'fa-microchip', label: 'Provedores LLM' },

  { sec: 'Utilitários' },
  { id: 'sitemap', icon: 'fa-map', label: 'Mapa de Telas' },
  { id: 'handoff', icon: 'fa-list-ul', label: 'Handoff e Tokens' },

  { sec: 'Ajuda' },
  // Rota React dentro do portal (/help/:manual): Manual do usuario e Documentacao tecnica.
  { id: 'help', icon: 'fa-circle-question', label: 'Manual do sistema' },
]

export const BUILT = new Set(['execution_memories', 'solution_patterns', 'playbooks', 'dashboard', 'activities', 'agents', 'skills', 'mcp_servers', 'llm_providers', 'handoff', 'audit_logs', 'users', 'access_requests', 'squads', 'roles', 'projects', 'sub_projects', 'technologies', 'prompt_templates', 'db_scripts', 'knowledge_qa', 'spec_assistant', 'rag_health', 'rag_documents', 'rag_folders', 'settings_personal', 'settings_system', 'sync', 'help'])

export function pathFor(id: string): string {
  return id === 'dashboard' ? '/' : `/${id}`
}
