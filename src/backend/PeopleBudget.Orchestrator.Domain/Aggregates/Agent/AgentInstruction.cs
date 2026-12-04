using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

public class AgentInstruction : Entity<AgentInstructionId>
{
  public AgentId AgentId { get; private set; }
  public string Category { get; private set; }
  public string Content { get; private set; }
  public int Order { get; private set; }

  /// <summary>Projeto dono do bloco (RIC-97, modelo overlay). Null = bloco do
  /// template compartilhado (read-only fora do Administrador Global); com valor =
  /// overlay adicionado pelo admin daquele projeto, injetado apenas nas execucoes
  /// dele.</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Proveniencia de sync (RIC-63): cada blob de instrucao/guardrail vem
  /// de um arquivo .ai/ proprio (instructions/*.md, guardrails/*.md). Null = nunca
  /// sincronizado.</summary>
  public CatalogProvenance? Provenance { get; private set; }

  internal AgentInstruction(
    AgentInstructionId id,
    AgentId agentId,
    string category,
    string content,
    int order,
    Guid? projectId = null)
  {
    Id = id;
    AgentId = agentId;
    Category = category;
    Content = content;
    Order = order;
    ProjectId = projectId;
  }

  private AgentInstruction() { }

  /// <summary>Registra a proveniencia do ultimo sync (RIC-63) desta instrucao.
  /// Metadado de sincronizacao; a persistencia e feita ao salvar o Agent dono.</summary>
  public void SetProvenance(CatalogProvenance provenance)
  {
    Provenance = provenance;
  }
}
