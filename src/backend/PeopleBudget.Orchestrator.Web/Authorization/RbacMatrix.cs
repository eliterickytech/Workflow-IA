using Microsoft.AspNetCore.Http;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Web.Authorization;

/// <summary>Matriz estatica de RBAC (RIC-15). Perfis restritos (Desenvolvedor/QA,
/// Product Owner desde a RIC-103 e Gestor desde a RIC-84) so acessam as areas da
/// allow-list; Administrador e Global passam direto. Desde a RIC-107 o default e
/// DENY: perfil nao reconhecido (role customizada sem perfil associado na tela
/// Funcoes) so acessa o piso minimo (<c>RbacAreaPolicy.Floor</c>). Os codigos de
/// area espelham os ids de item do menu do frontend.
///
/// Enforcement ESTRITO: em area restrita, o perfil restrito recebe 403 em QUALQUER
/// metodo. A unica excecao e uma whitelist fina de LEITURA (GET) com os endpoints
/// exatos que as 5 telas permitidas precisam consumir de areas restritas (ex.: o
/// wizard de Config pessoal lista subprojetos/tecnologias/provedores LLM/servidores
/// MCP; "Nova atividade" lista workflows/subprojetos/estimation-rule e busca a issue
/// no Jira).</summary>
public static class RbacMatrix
{
  /// <summary>Codigos de area usados no mapa central e nas anotacoes
  /// <see cref="RbacAreaAttribute"/>. Aliases da fonte unica
  /// <see cref="RbacAreaPolicy.Areas"/> (RIC-186) — manter os dois vocabularios
  /// identicos e responsabilidade da policy, nao daqui.</summary>
  public static class Areas
  {
    public const string SettingsPersonal = RbacAreaPolicy.Areas.SettingsPersonal;
    public const string Activities = RbacAreaPolicy.Areas.Activities;
    public const string SpecAssistant = RbacAreaPolicy.Areas.SpecAssistant;
    public const string KnowledgeQa = RbacAreaPolicy.Areas.KnowledgeQa;
    public const string Dashboard = RbacAreaPolicy.Areas.Dashboard;
    public const string Squads = RbacAreaPolicy.Areas.Squads;
    public const string PainelJira = RbacAreaPolicy.Areas.PainelJira;
    public const string DbScripts = RbacAreaPolicy.Areas.DbScripts;

    public const string Orchestration = RbacAreaPolicy.Areas.Orchestration;
    public const string UsersManagement = RbacAreaPolicy.Areas.UsersManagement;
    public const string Projects = RbacAreaPolicy.Areas.Projects;
    public const string KnowledgeAdmin = RbacAreaPolicy.Areas.KnowledgeAdmin;
    public const string Audit = RbacAreaPolicy.Areas.Audit;
    public const string Integrations = RbacAreaPolicy.Areas.Integrations;
    public const string SettingsSystem = RbacAreaPolicy.Areas.SettingsSystem;
  }

  /// <summary>Whitelist de LEITURA (GET): endpoints exatos, em areas restritas, que as
  /// 5 telas permitidas precisam. Fora desta lista, perfil restrito recebe 403 tambem
  /// em GET. (filesystem/browse fica fora do mapa de areas, entao ja e always-allow.)
  ///
  /// <para><c>/api/agents</c> entrou na RIC-227: o hook <c>step_completion</c> le o contrato
  /// de saida do agente por ali para validar a conclusao de cada etapa. Ficando de fora, o
  /// hook levava 403 e a validacao ficava DESLIGADA na pratica — sem que ninguem percebesse,
  /// porque a mensagem culpava a API. E leitura, e esta na mesma area de <c>/api/workflows</c>,
  /// que ja era liberado; escrita em agentes segue barrada pelo gate de area.</para></summary>
  private static readonly string[] ReadLookupPrefixes =
  {
    "/api/subprojects",
    "/api/technologies",
    "/api/llm-providers",
    "/api/mcp/servers",
    "/api/workflows",
    "/api/agents",
    "/api/admin/estimation-rule",
    "/api/jira/issue/",
  };

  /// <summary>Delegacao para a fonte unica da regra de perfil restrito
  /// (<see cref="ERbacProfileExtensions.IsRestricted"/>, RIC-181) — a mesma usada
  /// pelo escopo de dados por squad na Application.</summary>
  public static bool IsRestricted(ERbacProfile? profile) => profile.IsRestricted();

  /// <summary>Acesso por area — delega para a fonte unica
  /// <see cref="RbacAreaPolicy.IsAreaAllowed"/> (RIC-186): admin/global -> sempre;
  /// restrito conhecido -> allow-list; desconhecido -> piso minimo (RIC-107).</summary>
  public static bool IsAllowed(ERbacProfile? profile, string area)
    => RbacAreaPolicy.IsAreaAllowed(profile, area);

  /// <summary>True quando a area so aceita escrita de admin (RIC-185); delega para a
  /// fonte unica <see cref="RbacAreaPolicy.AdminWriteAreas"/>.</summary>
  public static bool RequiresAdminForWrite(string area)
    => RbacAreaPolicy.AdminWriteAreas.Contains(area);

  /// <summary>Lookup de LEITURA liberado mesmo em area restrita (whitelist fina). So
  /// GET e so os endpoints exatos consumidos pelas 5 telas permitidas.</summary>
  public static bool IsReadLookupAllowed(string httpMethod, string? path)
  {
    if (!HttpMethods.IsGet(httpMethod) || string.IsNullOrEmpty(path)) return false;
    foreach (var prefix in ReadLookupPrefixes)
      if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
    return false;
  }
}
