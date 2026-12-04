namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>Mapa central controller -> area de RBAC (RIC-15). Fonte unica que evita
/// espalhar <see cref="RbacAreaAttribute"/> em ~25 controllers. Anotacoes por ACTION
/// (via atributo) prevalecem sobre este mapa (ex.: as actions "me" do UsersController
/// e o "ask" do KnowledgeController). Chave = nome do controller SEM o sufixo
/// "Controller" (ex.: "Users" para UsersController).</summary>
public static class RbacAreaMap
{
  private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
  {
    ["Dashboard"] = RbacMatrix.Areas.Dashboard,
    ["SprintPanel"] = RbacMatrix.Areas.PainelJira,
    ["Activities"] = RbacMatrix.Areas.Activities,
    ["Executions"] = RbacMatrix.Areas.Activities,
    ["ExecutionChecklist"] = RbacMatrix.Areas.Activities,
    ["ExecutionProgress"] = RbacMatrix.Areas.Activities,
    ["HarnessActivities"] = RbacMatrix.Areas.Activities,
    ["SpecAssistant"] = RbacMatrix.Areas.SpecAssistant,

    ["Knowledge"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["RAG"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["DocumentKnowledge"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["KnowledgeAdmin"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["ExecutionMemories"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["SolutionPatterns"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["Playbooks"] = RbacMatrix.Areas.KnowledgeAdmin,
    ["Handoffs"] = RbacMatrix.Areas.Activities,

    ["Users"] = RbacMatrix.Areas.UsersManagement,
    ["Squads"] = RbacMatrix.Areas.Squads,
    ["Roles"] = RbacMatrix.Areas.UsersManagement,

    ["Audit"] = RbacMatrix.Areas.Audit,
    ["HookEvents"] = RbacMatrix.Areas.Audit,

    ["Agents"] = RbacMatrix.Areas.Orchestration,
    ["Skills"] = RbacMatrix.Areas.Orchestration,
    ["Tools"] = RbacMatrix.Areas.Orchestration,
    ["MCPTools"] = RbacMatrix.Areas.Orchestration,
    ["Workflows"] = RbacMatrix.Areas.Orchestration,
    ["PromptTemplates"] = RbacMatrix.Areas.Orchestration,
    ["DbScripts"] = RbacMatrix.Areas.DbScripts,

    ["Projects"] = RbacMatrix.Areas.Projects,
    ["SubProjects"] = RbacMatrix.Areas.Projects,
    ["Technologies"] = RbacMatrix.Areas.Projects,

    ["McpServers"] = RbacMatrix.Areas.Integrations,
    ["LlmProviders"] = RbacMatrix.Areas.Integrations,
    ["Jira"] = RbacMatrix.Areas.Integrations,

    ["Settings"] = RbacMatrix.Areas.SettingsSystem,
    ["EstimationRule"] = RbacMatrix.Areas.SettingsSystem,
    ["RoiSettings"] = RbacMatrix.Areas.SettingsSystem,
    ["ProductDatabases"] = RbacMatrix.Areas.SettingsSystem,
    ["CatalogSync"] = RbacMatrix.Areas.SettingsPersonal,
  };

  /// <summary>
  /// <c>CatalogSync</c> aponta para <c>SettingsPersonal</c>, e nao para <c>SettingsSystem</c>
  /// (RIC-264): sincronizar nao e operacao de Administrador — quem limita o alcance e o ESCOPO
  /// do run, os projetos que o usuario enxerga, nao o perfil dele.
  ///
  /// <para>Enquanto apontava para <c>SettingsSystem</c>, que esta em
  /// <c>RbacAreaPolicy.AdminWriteAreas</c>, todo POST de sincronizacao exigia admin e
  /// contradizia em silencio a decisao escrita no proprio <c>CatalogSyncController</c>. Seed e
  /// Prune seguem restritos, validados no controller por <c>RequiresAdmin(mode)</c>.</para>
  /// </summary>
  /// <summary>Area do controller, ou <c>null</c> se nao mapeado (sem restricao).</summary>
  public static string? ForController(string? controllerName)
    => controllerName is not null && Map.TryGetValue(controllerName, out var area) ? area : null;
}
