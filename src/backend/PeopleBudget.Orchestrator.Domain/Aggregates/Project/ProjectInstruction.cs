using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

public class SubProjectInstruction : Entity<SubProjectInstructionId>
{
  public SubProjectId SubProjectId { get; private set; }
  public string Category { get; private set; }
  public string Title { get; private set; }
  public string Content { get; private set; }
  public int Order { get; private set; }

  /// <summary>Proveniencia do ultimo sync com `.ai/hr-peoplebudget/stack` (RIC-83/RIC-63).
  /// Null enquanto a instrucao nunca foi sincronizada com um arquivo.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  internal SubProjectInstruction(
    SubProjectInstructionId id,
    SubProjectId subProjectId,
    string category,
    string title,
    string content,
    int order)
  {
    Id = id;
    SubProjectId = subProjectId;
    Category = category;
    Title = title;
    Content = content;
    Order = order;
  }

  private SubProjectInstruction() { }

  internal void Update(string category, string title, string content, int order)
  {
    Category = category;
    Title = title;
    Content = content;
    Order = order;
  }

  internal void SetOrder(int order) => Order = order;

  /// <summary>Aplica conteudo vindo do arquivo (sync import) + registra a proveniencia.</summary>
  internal void ApplySyncedContent(string content, CatalogProvenance provenance)
  {
    Content = content;
    Provenance = provenance;
  }

  /// <summary>Registra a proveniencia do sync (export/adocao de baseline) sem mexer no conteudo.</summary>
  internal void SetProvenance(CatalogProvenance provenance) => Provenance = provenance;
}
