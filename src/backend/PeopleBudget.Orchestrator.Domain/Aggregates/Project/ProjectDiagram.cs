using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Project;

public class SubProjectDiagram : Entity<SubProjectDiagramId>
{
  public SubProjectId SubProjectId { get; private set; }
  public string Name { get; private set; }
  public string Content { get; private set; }
  public string Format { get; private set; }

  /// <summary>Proveniencia do ultimo sync com `.ai/hr-peoplebudget/stack` (RIC-83/RIC-63).
  /// Null enquanto o diagrama nunca foi sincronizado com um arquivo.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  internal SubProjectDiagram(
    SubProjectDiagramId id,
    SubProjectId subProjectId,
    string name,
    string content,
    string format)
  {
    Id = id;
    SubProjectId = subProjectId;
    Name = name;
    Content = content;
    Format = format;
  }

  private SubProjectDiagram() { }

  internal void Update(string name, string content, string format)
  {
    Name = name;
    Content = content;
    Format = format;
  }

  /// <summary>Aplica conteudo vindo do arquivo (sync import) + registra a proveniencia.</summary>
  internal void ApplySyncedContent(string content, CatalogProvenance provenance)
  {
    Content = content;
    Provenance = provenance;
  }

  /// <summary>Registra a proveniencia do sync (export/adocao de baseline) sem mexer no conteudo.</summary>
  internal void SetProvenance(CatalogProvenance provenance) => Provenance = provenance;
}
