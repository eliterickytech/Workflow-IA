using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
namespace PeopleBudget.Orchestrator.Application.Models.CatalogSync;

/// <summary>
/// Escopo de uma sincronizacao (ADR-001, RIC-176): estado, lock e historico sao
/// por (usuario, projeto), nunca globais. O escopo <see cref="System"/> (zeros)
/// representa execucoes sem usuario: warm-up de boot e verificacoes de saude.
/// </summary>
public sealed record CatalogSyncScope(Guid UserId, Guid ProjectId)
{
  public static readonly CatalogSyncScope System = new(Guid.Empty, Guid.Empty);

  /// <summary>Projetos que o usuario do escopo pode enxergar (RIC-191): null = todos
  /// (Administrador Global e execucoes de sistema). As familias por projeto
  /// restringem scan e orfaos a este conjunto — um usuario nunca sincroniza (nem
  /// marca como pendente de remocao) conteudo de produto ao qual nao tem acesso.</summary>
  public IReadOnlyCollection<Guid>? AccessibleProjectIds { get; init; }

  /// <summary>Perfil de capacidades do usuario do escopo (RIC-201): as familias
  /// que renderizam catalogo filtram os itens pelo `requires`. Null = sem filtro
  /// (execucoes de sistema/administrativas, que enxergam o catalogo completo).</summary>
  public Domain.ValueObjects.UserCapabilityProfile? CapabilityProfile { get; init; }

  public string? OnlyFamily { get; init; }

  public Func<int, int, string, Task>? ReportItemProgress { get; init; }

  public bool ReadOnly { get; init; }

  public Func<string, Task>? ReportProgress { get; init; }

  public bool AllowsProject(Guid projectId)
    => AccessibleProjectIds is null || AccessibleProjectIds.Contains(projectId);
}
