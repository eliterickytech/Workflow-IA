using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

// NOTA: namespace na raiz (...Aggregates) de proposito, ver AgentInstructionTests.
// O construtor de AgentTool e internal; exercitamos via Agent.AssignTool.
namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

public class AgentToolTests
{
  private static Agent NewAgent()
    => Agent.Create("Ana", "faz codigo", Guid.NewGuid());

  [Fact]
  public void AssignTool_SetsToolIdAndDefaults()
  {
    var agent = NewAgent();
    var toolId = ToolId.CreateNew();

    var tool = agent.AssignTool(toolId);

    Assert.Equal(toolId, tool.ToolId);
    Assert.True(tool.IsActive);
    Assert.NotEqual(Guid.Empty, tool.Id.Value);
  }

  [Fact]
  public void AssignTool_SetsCreatedAtAndNullUpdatedAt()
  {
    var agent = NewAgent();

    var tool = agent.AssignTool(ToolId.CreateNew());

    Assert.NotEqual(default, tool.CreatedAt);
    Assert.Null(tool.UpdatedAt);
  }
}
