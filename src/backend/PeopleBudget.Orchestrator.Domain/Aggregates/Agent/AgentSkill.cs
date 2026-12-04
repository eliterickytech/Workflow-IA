using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

/// <summary>
/// Atribuicao de uma Skill a um Agent. Entidade embedada em
/// `agents.skills[]` com `_id` proprio (CSUUID). Vinculo com o Agent
/// pai e implicito pela hierarquia do documento — nao ha campo agentId.
/// </summary>
public class AgentSkill : Entity<AgentSkillId>
{
  public SkillId SkillId { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono da atribuicao (RIC-97, modelo overlay). Null = skill
  /// default do template compartilhado; com valor = adicionada pelo admin daquele
  /// projeto e ativa apenas nas execucoes dele.</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }

  internal AgentSkill(AgentSkillId id, SkillId skillId, Guid? projectId = null)
  {
    Id = id;
    SkillId = skillId;
    IsActive = true;
    ProjectId = projectId;
    CreatedAt = DateTime.UtcNow;
    UpdatedAt = null;
  }

  private AgentSkill() { }
}
