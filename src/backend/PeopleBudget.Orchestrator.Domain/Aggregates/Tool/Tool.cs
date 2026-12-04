using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Tool;

/// <summary>
/// Catalogo standalone de tools (colecao `tools`). Fonte de verdade das tools
/// que os agentes podem usar; `agents.tools[].toolId` referencia este _id.
/// </summary>
public class Tool : AggregateRoot<ToolId>, IProjectScoped
{
  /// <summary>Identificador/chave da tool (ex.: "search_designs").</summary>
  public string Name { get; private set; } = default!;
  /// <summary>Rotulo amigavel exibido na tela (cai no Name se ausente).</summary>
  public string DisplayName { get; private set; } = default!;
  /// <summary>Descricao/conteudo livre da tool (o que ela faz, como usar).</summary>
  public string Content { get; private set; } = default!;
  /// <summary>Quando a tool e usada: a situacao em que o agente recorre a ela. Vazio = nao cadastrado.</summary>
  public string WhenToUse { get; private set; } = string.Empty;
  /// <summary>Exemplo concreto de uso, para quem le o catalogo. Vazio = nao cadastrado.</summary>
  public string Example { get; private set; } = string.Empty;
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

  private Tool() { }

  public static Tool Create(
    string name,
    Guid createdBy,
    string? displayName = null,
    string? content = null,
    string? whenToUse = null,
    string? example = null)
  {
    var now = DateTime.UtcNow;
    var trimmedName = name.Trim();
    return new Tool
    {
      Id = ToolId.CreateNew(),
      Name = trimmedName,
      DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedName : displayName.Trim(),
      Content = (content ?? string.Empty).Trim(),
      WhenToUse = (whenToUse ?? string.Empty).Trim(),
      Example = (example ?? string.Empty).Trim(),
      CreatedBy = createdBy,
      UpdatedBy = null,
      IsActive = true,
      CreatedAt = now,
      UpdatedAt = now
    };
  }

  /// <summary>Atualiza a tool. <paramref name="whenToUse"/> e <paramref name="example"/> nulos
  /// mantem o valor atual: cliente que ainda nao conhece os campos nao apaga o que foi cadastrado.</summary>
  public void Update(
    string name,
    Guid updatedBy,
    string? displayName = null,
    string? content = null,
    string? whenToUse = null,
    string? example = null)
  {
    Name = name.Trim();
    DisplayName = string.IsNullOrWhiteSpace(displayName) ? Name : displayName.Trim();
    Content = (content ?? string.Empty).Trim();
    if (whenToUse is not null)
      WhenToUse = whenToUse.Trim();
    if (example is not null)
      Example = example.Trim();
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
