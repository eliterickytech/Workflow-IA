using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Authorization;

/// <summary>Fonte UNICA da politica de areas do RBAC (RIC-186). Antes a matriz vivia
/// duplicada por convencao de strings entre a API (<c>RbacMatrix</c>) e o frontend
/// (<c>rbac.ts</c>); agora a API delega para ca e o frontend consome as areas
/// efetivas servidas em <c>GET /api/users/me</c> (<c>UserDto.AllowedAreas</c>).
/// Item novo de menu/area passa a ser cadastrado em UM lugar.
///
/// DECISAO (RIC-85, operador 29/07/2026): o perfil Administrador do projeto e
/// FULL-ACCESS por area — nao ha (nem deve haver) matriz fina para ele. O corte do
/// Administrador e por ESCOPO DE PROJETO (ProjectScope/memberships, RIC-87) e o
/// Administrador Global (RIC-86) ve todos os projetos. Nao tratar como pendencia.</summary>
public static class RbacAreaPolicy
{
  /// <summary>Codigos de area. Espelham os ids de item do menu do Portal.</summary>
  public static class Areas
  {
    public const string SettingsPersonal = "settings_personal";
    public const string Activities = "activities";
    public const string SpecAssistant = "spec_assistant";
    public const string KnowledgeQa = "knowledge_qa";
    public const string Dashboard = "dashboard";
    public const string Squads = "squads";
    public const string PainelJira = "painel_jira";
    public const string DbScripts = "db_scripts";

    public const string Orchestration = "orchestration";
    public const string UsersManagement = "users_mgmt";
    public const string Projects = "projects";
    public const string KnowledgeAdmin = "knowledge_admin";
    public const string Audit = "audit";
    public const string Integrations = "integrations";
    public const string SettingsSystem = "settings_system";
  }

  /// <summary>Allow-list compartilhada por TODOS os perfis restritos: Desenvolvedor e
  /// QA (RIC-15), Product Owner (RIC-103) e Gestor (RIC-84). Squads (RIC-184) entra
  /// como leitura da propria equipe. O Painel Jira (RIC-255) entra por ser
  /// acompanhamento diario de sprint — quem trabalha na sprint precisa enxerga-la, e
  /// o painel so le o board com a credencial do proprio usuario.</summary>
  public static readonly IReadOnlySet<string> RestrictedAllowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
  {
    Areas.SettingsPersonal,
    Areas.Activities,
    Areas.SpecAssistant,
    Areas.KnowledgeQa,
    Areas.Dashboard,
    Areas.Squads,
    Areas.PainelJira,
  };

  /// <summary>Areas que, entre os perfis restritos, so o Desenvolvedor recebe. Os scripts de banco
  /// leem e gravam no banco do produto: sao trabalho de quem desenvolve, nao de QA, PO ou Gestor.</summary>
  public static readonly IReadOnlySet<string> DeveloperAllowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
  {
    Areas.DbScripts,
  };

  /// <summary>Piso MINIMO do default-deny (RIC-107): areas que um usuario cujo perfil
  /// nao foi resolvido (role customizada sem perfil associado na tela Funcoes)
  /// mantem — o Painel e a Configuracao Pessoal, sem as quais ele nao completa nem o
  /// onboarding. Todo o resto e negado ate o admin associar um perfil a role.</summary>
  public static readonly IReadOnlySet<string> Floor = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
  {
    Areas.Dashboard,
    Areas.SettingsPersonal,
  };

  /// <summary>Areas administrativas onde ESCRITA (nao-GET) exige admin (RIC-185).</summary>
  public static readonly IReadOnlySet<string> AdminWriteAreas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
  {
    Areas.Orchestration,
    Areas.UsersManagement,
    Areas.Projects,
    Areas.KnowledgeAdmin,
    Areas.Audit,
    Areas.Integrations,
    Areas.SettingsSystem,
    Areas.Squads,
  };

  /// <summary>Decisao central de acesso por area (RIC-107): Administrador e Global
  /// veem tudo; perfis restritos conhecidos usam a allow-list; perfil DESCONHECIDO
  /// (<c>null</c>) cai no default-deny e so acessa o <see cref="Floor"/>.</summary>
  public static bool IsAreaAllowed(ERbacProfile? profile, string area)
    => profile is null
      ? Floor.Contains(area)
      : !profile.IsRestricted() || RestrictedAllowed.Contains(area)
        || (profile == ERbacProfile.Developer && DeveloperAllowed.Contains(area));

  /// <summary>Areas efetivas do perfil, o contrato servido ao frontend:
  /// <c>null</c> = perfil NAO restrito (ve todas as areas); perfil desconhecido
  /// devolve o <see cref="Floor"/> (default-deny, RIC-107).</summary>
  public static IReadOnlyList<string>? AllowedAreasFor(ERbacProfile? profile)
    => profile is null
      ? Floor.OrderBy(a => a, StringComparer.Ordinal).ToList()
      : profile.IsRestricted()
        ? RestrictedAllowed.Concat(profile == ERbacProfile.Developer ? DeveloperAllowed : Enumerable.Empty<string>())
          .OrderBy(a => a, StringComparer.Ordinal).ToList()
        : null;
}
