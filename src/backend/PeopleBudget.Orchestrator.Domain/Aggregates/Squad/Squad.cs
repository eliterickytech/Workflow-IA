using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Squad;

/// <summary>Squad/area de trabalho do orquestrador. Cada usuario pode estar
/// vinculado a uma ou mais squads via UserSquad (M:N pelo campo `Area`
/// = Squad.Slug). A query de adocao do dashboard agrega execucoes por squad.</summary>
public class Squad : AggregateRoot<SquadId>
{
  public string Name { get; private set; } = default!;
  public string Slug { get; private set; } = default!;
  public string? Description { get; private set; }
  /// <summary>Projeto/empresa (tenant) ao qual a squad pertence. Null = legado/global.</summary>
  public ProjectId? ProjectId { get; private set; }
  public bool IsActive { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Squad() { }

  public static Squad Create(string name, string slug, string? description, Guid createdBy, ProjectId? projectId = null)
  {
    if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));
    if (string.IsNullOrWhiteSpace(slug)) throw new ArgumentException("Slug is required.", nameof(slug));
    return new Squad
    {
      Id = SquadId.CreateNew(),
      Name = name.Trim(),
      Slug = slug.Trim().ToLowerInvariant(),
      Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
      ProjectId = projectId,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  public void Update(string name, string? description, Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Associa a squad a um projeto (tenant) ou, com <c>null</c>, a torna global
  /// (visivel em todos os projetos). Quem pode fazer o que e regra da aplicacao.</summary>
  public void AssignProject(ProjectId? projectId, Guid updatedBy)
  {
    if (projectId is not null && projectId.Value == Guid.Empty)
      throw new ArgumentException("ProjectId invalido.", nameof(projectId));
    ProjectId = projectId;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Activate(Guid updatedBy)
  {
    IsActive = true;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }
}
