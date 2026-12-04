using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

/// <summary>
/// Tool atribuida a um Agent. Entidade embedada em `agents.tools[]` com
/// `_id` proprio (CSUUID). Referencia o catalogo standalone de tools
/// (colecao `tools`) por `toolId` (CSUUID) — antes referenciava por nome.
/// </summary>
public class AgentTool : Entity<AgentToolId>
{
  /// <summary>FK -> tools._id (CSUUID) no catalogo standalone.</summary>
  public ToolId ToolId { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono da atribuicao (RIC-97, modelo overlay). Null = tool
  /// default do template compartilhado; com valor = adicionada pelo admin daquele
  /// projeto e ativa apenas nas execucoes dele.</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }

  internal AgentTool(AgentToolId id, ToolId toolId, Guid? projectId = null)
  {
    Id = id;
    ToolId = toolId;
    IsActive = true;
    ProjectId = projectId;
    CreatedAt = DateTime.UtcNow;
    UpdatedAt = null;
  }

  private AgentTool() { }
}
