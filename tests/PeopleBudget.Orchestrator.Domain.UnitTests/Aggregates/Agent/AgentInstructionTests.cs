using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;

// NOTA: namespace propositalmente na raiz (...Aggregates), NAO ...Aggregates.Agent.
// Um namespace filho "Agent" sombrearia o tipo Agent usado por AgentTests.cs
// (que vive em ...Aggregates) e quebraria a compilacao. O construtor de
// AgentInstruction e internal, entao exercitamos via Agent.AddInstruction.
namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

public class AgentInstructionTests
{
  private static Agent NewAgent()
    => Agent.Create("Ana", "faz codigo", Guid.NewGuid());

  [Fact]
  public void AddInstruction_SetsAllProperties()
  {
    var agent = NewAgent();

    agent.AddInstruction("system", "seja util", 3);

    var instruction = Assert.Single(agent.Instructions);
    Assert.Equal("system", instruction.Category);
    Assert.Equal("seja util", instruction.Content);
    Assert.Equal(3, instruction.Order);
    Assert.Equal(agent.Id, instruction.AgentId);
    Assert.NotEqual(Guid.Empty, instruction.Id.Value);
  }

  [Fact]
  public void AddInstruction_MultipleTimes_PreservesEachValue()
  {
    var agent = NewAgent();

    agent.AddInstruction("system", "primeira", 1);
    agent.AddInstruction("user", "segunda", 2);

    Assert.Equal(2, agent.Instructions.Count);
    Assert.Contains(agent.Instructions, i => i.Category == "user" && i.Content == "segunda" && i.Order == 2);
  }
}
