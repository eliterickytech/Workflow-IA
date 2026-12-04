namespace PeopleBudget.Orchestrator.Domain.Aggregates.Activity;

/// <summary>Elemento de `activities.subProjectIds[]`: `_id` (CSUUID) proprio +
/// FK `subProjectId` -> projects.subProjects[]._id. Convencao: todo elemento de
/// array carrega o seu proprio `_id` (igual a users.roleIds/squadIds).
/// Carrega tambem o rastro fisico da projecao por atividade (ADR-001 secao 7):
/// onde o subconjunto foi materializado e quando a pasta foi limpa.</summary>
public class ActivitySubProjectRef
{
  public Guid Id { get; private set; }
  public Guid SubProjectId { get; private set; }

  /// <summary>Raiz do subprojeto onde o subconjunto foi projetado; null = nunca projetado.</summary>
  public string? MaterializedPath { get; private set; }

  /// <summary>Quando a pasta projetada foi limpa (apos os 3 gates); null = nao limpa.</summary>
  public DateTime? CleanedAt { get; private set; }

  private ActivitySubProjectRef() { }

  public static ActivitySubProjectRef Create(Guid subProjectId)
    => new() { Id = Guid.NewGuid(), SubProjectId = subProjectId };

  internal void SetMaterialized(string path)
  {
    MaterializedPath = path;
    CleanedAt = null;
  }

  internal void SetCleaned(DateTime at) => CleanedAt = at;
}
