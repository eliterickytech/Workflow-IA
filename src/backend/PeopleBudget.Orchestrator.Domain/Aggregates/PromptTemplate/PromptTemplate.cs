using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;

public class PromptTemplate : AggregateRoot<PromptTemplateId>, IProjectScoped
{
  /// <summary>Identificador interno/chave do template (ex.: "Spec Writer").</summary>
  public string Name { get; private set; } = default!;
  /// <summary>Rotulo amigavel exibido na tela (cai no Name se ausente).</summary>
  public string DisplayName { get; private set; } = default!;
  public string Content { get; private set; } = default!;
  public string Version { get; private set; } = default!;
  /// <summary>Descricao livre do template.</summary>
  public string Description { get; private set; } = default!;
  /// <summary>Categoria de agrupamento (texto): DevOps, Skills, Agents, Component, MongoDB…</summary>
  public string GroupBy { get; private set; } = default!;
  /// <summary>Texto curto exibido ao passar o mouse sobre o template na tela.</summary>
  public string Tooltip { get; private set; } = default!;
  /// <summary>Guid (CSUUID) do usuario que criou — users._id (padrao Activity).</summary>
  public Guid CreatedBy { get; private set; }
  /// <summary>Guid (CSUUID) do ultimo usuario que atualizou — users._id.</summary>
  public Guid? UpdatedBy { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (visivel a todos).</summary>
  public Guid? ProjectId { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): amarra este doc ao arquivo .ai/ e
  /// habilita a deteccao de drift por hash. Null = nunca sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  private PromptTemplate() { }

  public static PromptTemplate Create(
    string name,
    string content,
    Guid createdBy,
    string? displayName = null,
    string? groupBy = null,
    string? description = null,
    string? tooltip = null,
    string? version = null)
  {
    var now = DateTime.UtcNow;
    var trimmedName = name.Trim();
    return new PromptTemplate
    {
      Id = PromptTemplateId.CreateNew(),
      Name = trimmedName,
      DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedName : displayName.Trim(),
      Content = content ?? string.Empty,
      Version = string.IsNullOrWhiteSpace(version) ? "v1" : version.Trim(),
      Description = (description ?? string.Empty).Trim(),
      GroupBy = (groupBy ?? string.Empty).Trim(),
      Tooltip = (tooltip ?? string.Empty).Trim(),
      CreatedBy = createdBy,
      UpdatedBy = null,
      IsActive = true,
      CreatedAt = now,
      UpdatedAt = now
    };
  }

  public void Update(
    string name,
    string content,
    Guid updatedBy,
    string? displayName = null,
    string? groupBy = null,
    string? description = null,
    string? tooltip = null,
    string? version = null)
  {
    Name = name.Trim();
    DisplayName = string.IsNullOrWhiteSpace(displayName) ? Name : displayName.Trim();
    Content = content ?? string.Empty;
    Description = (description ?? string.Empty).Trim();
    GroupBy = (groupBy ?? string.Empty).Trim();
    Tooltip = (tooltip ?? string.Empty).Trim();
    if (!string.IsNullOrWhiteSpace(version))
      Version = version.Trim();
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63). Nao mexe em
  /// UpdatedAt: e metadado de sincronizacao, nao alteracao de conteudo.</summary>
  public void SetProvenance(CatalogProvenance provenance)
  {
    Provenance = provenance;
  }

  /// <summary>Define/limpa o projeto dono (RIC-87). Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }
}
