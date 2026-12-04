import { Routes, Route, Navigate, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from './lib/auth'
import { isRouteAllowed } from './lib/rbac'
import { PreflightBootGate } from './components/preflight/PreflightBootGate'
import { ReadinessGate } from './components/preflight/ReadinessGate'
import { useReadiness } from './components/preflight/readiness'
import { AppShell } from './components/layout/AppShell'
import { Login } from './pages/Login'
import { RequestAccess } from './pages/RequestAccess'
import { AreaRequestAccess } from './pages/Area/AreaRequestAccess'
import { AreaLanding } from './pages/Area/AreaLanding'
import { DefinirSenha } from './pages/DefinirSenha'
import { Dashboard } from './pages/Dashboard/Dashboard'
import { SprintPanelPage } from './pages/SprintPanel/SprintPanelPage'
import { ExecutionDetail } from './pages/Executions/ExecutionDetail'
import { ActivitiesPage } from './pages/Activities/ActivitiesPage'
import { OnboardingPage } from './pages/Onboarding/OnboardingPage'
import { ActivityLiveRedirect } from './pages/Activities/ActivityLiveRedirect'
import { ActivityLivePage } from './pages/Activities/ActivityLivePage'
import { UsersPage } from './pages/Users/UsersPage'
import { AccessRequestsQueuePage } from './pages/AccessRequests/AccessRequestsQueuePage'
import { SquadsPage } from './pages/Squads/SquadsPage'
import { ProjectsPage } from './pages/Projects/ProjectsPage'
import { SubProjectsPage } from './pages/SubProjects/SubProjectsPage'
import { SubProjectContentPage } from './pages/SubProjects/SubProjectContentPage'
import { TechnologiesPage } from './pages/Technologies/TechnologiesPage'
import { PromptTemplatesPage } from './pages/PromptTemplates/PromptTemplatesPage'
import { DbScriptsPage } from './pages/DbScripts/DbScriptsPage'
import { KnowledgeQaPage } from './pages/Knowledge/KnowledgeQaPage'
import { SpecAssistantPage } from './pages/SpecAssistant/SpecAssistantPage'
import { RagHealthPage } from './pages/Knowledge/RagHealthPage'
import { RagDocumentsPage } from './pages/Knowledge/RagDocumentsPage'
import { RagFoldersPage } from './pages/Knowledge/RagFoldersPage'
import { AgentsPage } from './pages/Agents/AgentsPage'
import { WorkflowsPage } from './pages/Workflows/WorkflowsPage'
import { ToolsPage } from './pages/Tools/ToolsPage'
import { SkillsPage } from './pages/Skills/SkillsPage'
import { McpServersPage } from './pages/Mcp/McpServersPage'
import { LlmProvidersPage } from './pages/Llm/LlmProvidersPage'
import { HandoffPage } from './pages/Handoff/HandoffPage'
import { AuditLogsPage } from './pages/AuditLogs/AuditLogsPage'
import { RolesPage } from './pages/Roles/RolesPage'
import { SettingsPage } from './pages/Settings/SettingsPage'
import { CatalogSyncRedirect } from './pages/Sync/CatalogSyncRedirect'
import { SyncEnvironmentPage } from './pages/Sync/SyncEnvironmentPage'
import { PersonalSettingsHubPage } from './pages/Configuracao/PersonalSettingsHubPage'
import { GenericCrud } from './pages/GenericCrud'
import { HelpPage } from './pages/Help/HelpPage'
import { CuratedKnowledgePage } from './pages/Knowledge/CuratedKnowledgePage'
import { ExecutionMemoriesPage } from './pages/Knowledge/ExecutionMemoriesPage'

function RequireAuth() {
  const { isAuthenticated, loading } = useAuth()
  const location = useLocation()

  if (loading) {
    return (
      <div className="page-loading">
        <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Carregando…
      </div>
    )
  }
  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  }
  return <Outlet />
}

// RBAC (RIC-15): guard por perfil. Dev/QA que acessam por URL direta uma rota fora
// da allow-list (ex.: /users) sao redirecionados ao Painel. Perfis nao restritos passam.
function RequireRole() {
  const { user } = useAuth()
  const location = useLocation()
  if (!isRouteAllowed(user, location.pathname)) {
    return <Navigate to="/" replace />
  }
  return <Outlet />
}

// RIC-157: Gate 2. Usuario travado por falta de LLM funcional (nao-admin) so pode
// acessar a Configuracao pessoal — navegacao direta por URL para qualquer outra rota
// e redirecionada para la. Admin/global-admin nunca ficam travados (backend `exempt`).
function RequireReadiness() {
  const { locked } = useReadiness()
  const location = useLocation()
  // /sync fica liberada: antes ela vivia fora do shell (e do gate) e sincronizar o ambiente
  // nao depende de LLM funcional.
  // /help tambem: o manual explica justamente como destravar.
  if (locked && !location.pathname.startsWith('/settings/personal') && location.pathname !== '/sync'
    && !location.pathname.startsWith('/help')) {
    return <Navigate to="/settings/personal" replace />
  }
  return <Outlet />
}

// RIC-264: o gate que obrigava a sincronizar antes de entrar no portal SAIU. Ele
// existia (RIC-197) para garantir que os espelhos de skill dos harness fossem
// materializados, mas o preco era uma escrita em disco que ninguem pediu a cada
// sessao -- foi assim que secoes inteiras do AGENTS.md sumiram sem erro nenhum.
// A divergencia de catalogo continua sendo detectada e avisa no sino; sincronizar
// virou acao explicita, pelo menu Configuracoes > Sincronizacao (/sync, que tambem
// absorveu o antigo /settings/catalog-sync como aba Catalogo).

export default function App() {
  return (
    <PreflightBootGate>
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route path="/request-access" element={<RequestAccess />} />
      {/* RIC-78: rotas publicas escopadas por area. /workflow (sem slug) = landing
          neutra; /workflow/:slug resolve a area e escopa a solicitacao de acesso. */}
      <Route path="/workflow" element={<AreaLanding />} />
      <Route path="/workflow/:slug" element={<AreaRequestAccess />} />
      <Route path="/definir-senha" element={<DefinirSenha />} />
      <Route element={<RequireAuth />}>
        <Route path="/onboarding" element={<OnboardingPage />} />
        <Route element={<ReadinessGate />}>
        <Route element={<RequireRole />}>
        <Route element={<RequireReadiness />}>
        <Route element={<AppShell />}>
          <Route index element={<Dashboard />} />
          <Route path="painel/jira" element={<SprintPanelPage />} />
          {/* A lista de execucoes foi removida (espelhava Atividades); o detalhe
              de uma execucao continua acessivel via drill-down das Atividades. */}
          <Route path="executions/:id" element={<ExecutionDetail />} />
          <Route path="activities" element={<ActivitiesPage />} />
          <Route path="activities/:id/live" element={<ActivityLivePage />} />
          <Route path="activities/:id" element={<ActivityLiveRedirect />} />
          <Route path="users" element={<UsersPage />} />
          <Route path="access_requests" element={<AccessRequestsQueuePage />} />
          <Route path="squads" element={<SquadsPage />} />
          <Route path="projects" element={<ProjectsPage />} />
          <Route path="sub_projects" element={<SubProjectsPage />} />
          <Route path="sub_projects/:id/content" element={<SubProjectContentPage />} />
          <Route path="technologies" element={<TechnologiesPage />} />
          <Route path="agents" element={<AgentsPage />} />
          <Route path="workflows" element={<WorkflowsPage />} />
          <Route path="skills" element={<SkillsPage />} />
          <Route path="tools" element={<ToolsPage />} />
          <Route path="mcp_servers" element={<McpServersPage />} />
          <Route path="llm_providers" element={<LlmProvidersPage />} />
          <Route path="handoff" element={<HandoffPage />} />
          <Route path="audit_logs" element={<AuditLogsPage />} />
          <Route path="roles" element={<RolesPage />} />
          <Route path="prompt_templates" element={<PromptTemplatesPage />} />
          <Route path="db_scripts" element={<DbScriptsPage />} />
          <Route path="knowledge_qa" element={<KnowledgeQaPage />} />
          <Route path="spec_assistant" element={<SpecAssistantPage />} />
          <Route path="rag_health" element={<RagHealthPage />} />
          <Route path="rag_documents" element={<RagDocumentsPage />} />
          <Route path="rag_folders" element={<RagFoldersPage />} />
          <Route path="execution_memories" element={<ExecutionMemoriesPage />} />
          <Route path="solution_patterns" element={<CuratedKnowledgePage key="patterns" kind="solution-patterns" />} />
          <Route path="playbooks" element={<CuratedKnowledgePage key="playbooks" kind="playbooks" />} />
          {/* Configuracao PESSOAL (wizard de ambiente) e DE SISTEMA (hub) separadas. */}
          <Route path="settings/personal" element={<PersonalSettingsHubPage />} />
          <Route path="settings/system" element={<SettingsPage />} />
          <Route path="sync" element={<SyncEnvironmentPage />} />
          <Route path="settings/catalog-sync" element={<CatalogSyncRedirect />} />
          <Route path="settings" element={<Navigate to="/settings/system" replace />} />
          <Route path="configuracao" element={<Navigate to="/settings/personal" replace />} />
          {/* Manual do sistema: guias HTML publicados a partir de docs/. */}
          <Route path="help" element={<Navigate to="/help/usuario" replace />} />
          <Route path="help/:manual" element={<HelpPage />} />
          <Route path="*" element={<GenericCrud />} />
        </Route>
        </Route>
        </Route>
        </Route>
      </Route>
    </Routes>
    </PreflightBootGate>
  )
}
