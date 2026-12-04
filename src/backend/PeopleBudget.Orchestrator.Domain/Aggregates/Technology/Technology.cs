using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Technology;

/// <summary>Tecnologia/stack do catalogo (C#, Angular, Banco de Dados...). Cada
/// SubProject referencia uma Technology por Id, para os agentes saberem em qual
/// stack atuar. Cor/icone sao usados pela UI (chip do PortalAdmin).</summary>
public class Technology : AggregateRoot<TechnologyId>, IProjectScoped
{
  public string Name { get; private set; } = default!;
  public string? Description { get; private set; }
  public string? Color { get; private set; }
  public string? Icon { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (visivel a todos).</summary>
  public Guid? ProjectId { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Technology() { }

  public static Technology Create(string name, string? description, string? color, string? icon, Guid createdBy)
  {
    if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Nome da tecnologia e obrigatorio.", nameof(name));
    return new Technology
    {
      Id = TechnologyId.CreateNew(),
      Name = name.Trim(),
      Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
      Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim(),
      Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim(),
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  public void Update(string name, string? description, string? color, string? icon, Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim();
    Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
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

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }
}
