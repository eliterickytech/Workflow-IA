namespace PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

/// <summary>
/// Configuracao de sistema por projeto, centralizada na collection
/// `project_settings` — um documento por projeto (<c>_id</c> proprio CSUUID +
/// <c>projectId</c>). Cada secao e um sub-objeto isolado, para que salvar uma
/// nao sobrescreva as outras (update parcial via $set no repositorio).
///
/// Hoje: <c>rule.estimation</c>. Futuro: <c>roi</c> e demais secoes entram como
/// sub-objetos irmaos, sem re-migracao.
/// </summary>
public class ProjectSettings
{
  /// <summary>Id proprio do documento (CSUUID). Nao e o projectId.</summary>
  public Guid Id { get; set; } = Guid.NewGuid();

  /// <summary>Projeto dono destas configuracoes. Indice unico garante 1:1 (M089).</summary>
  public Guid ProjectId { get; set; }

  /// <summary>Regras de negocio do projeto (por ora, a de estimativa).</summary>
  public RuleSettings Rule { get; set; } = new();

  /// <summary>Configuracao de ROI do projeto. Null = ainda nao configurada
  /// (o calculo do dashboard cai no fallback do appsettings).</summary>
  public RoiSettings? Roi { get; set; }

  /// <summary>Configuracao de DevOps do projeto (RIC-160): Azure DevOps
  /// org/project/targetBranch. Substitui projects.azureDevOps do config.json.
  /// Null = nao configurada. Os repositorios NAO vivem aqui — sao os SubProjects.</summary>
  public DevOpsSettings? DevOps { get; set; }

  /// <summary>Bancos do produto por ambiente (dev, hml, prod), cadastrados pelo admin do
  /// projeto. Cada um vira um servidor MCP de leitura proprio.</summary>
  public List<ProductDatabaseEnvironment> ProductDatabases { get; set; } = new();
}

/// <summary>Configuracao de Azure DevOps por projeto (RIC-160), sob <c>devOps</c>.</summary>
public class DevOpsSettings
{
  public string? Organization { get; set; }
  public string? Project { get; set; }
  public string? TargetBranch { get; set; }
}

/// <summary>Agrupa as regras de negocio do projeto sob <c>rule</c>.</summary>
public class RuleSettings
{
  public EstimationRule Estimation { get; set; } = new();
}
