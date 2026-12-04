using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

// NOTA: namespace na raiz (...Aggregates) de proposito, ver AgentInstructionTests.
// O construtor de AgentSkill e internal; exercitamos via Agent.AssignSkill.
namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

public class AgentSkillTests
{
  private static Agent NewAgent()
    => Agent.Create("Ana", "faz codigo", Guid.NewGuid());

  [Fact]
  public void AssignSkill_SetsProperties()
  {
    var agent = NewAgent();
    var skillId = SkillId.CreateNew();

    agent.AssignSkill(skillId);

    var agentSkill = Assert.Single(agent.Skills);
    Assert.Equal(skillId, agentSkill.SkillId);
    Assert.True(agentSkill.IsActive);
    Assert.NotEqual(Guid.Empty, agentSkill.Id.Value);
  }

  [Fact]
  public void AssignSkill_SetsCreatedAtAndActive()
  {
    var agent = NewAgent();

    agent.AssignSkill(SkillId.CreateNew());

    var agentSkill = agent.Skills.First();
    Assert.True(agentSkill.IsActive);
    Assert.NotEqual(default, agentSkill.CreatedAt);
    Assert.Null(agentSkill.UpdatedAt);
  }
}
