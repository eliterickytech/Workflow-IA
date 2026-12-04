using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Models;

// Records de dados: cobre construcao, exposicao das propriedades e igualdade
// por valor (semantica de record).
public class GroupChatResultTests
{
  [Fact]
  public void GroupChatResult_ExposesConstructorValues()
  {
    var turns = new List<GroupChatTurn> { new("AgentA", "output-a", 3, 0.03m) };

    var result = new GroupChatResult("consolidated", 10, 2.5m, turns);

    Assert.Equal("consolidated", result.ConsolidatedOutput);
    Assert.Equal(10, result.TotalTokensUsed);
    Assert.Equal(2.5m, result.TotalCostUsd);
    Assert.Same(turns, result.Turns);
  }

  [Fact]
  public void GroupChatTurn_ExposesConstructorValues()
  {
    var turn = new GroupChatTurn("AgentA", "the-output", 7, 0.07m);

    Assert.Equal("AgentA", turn.AgentName);
    Assert.Equal("the-output", turn.Output);
    Assert.Equal(7, turn.TokensUsed);
    Assert.Equal(0.07m, turn.CostUsd);
  }

  [Fact]
  public void AllCostReported_SoQuandoTodosOsTurnosInformaramCusto()
  {
    var reported = new GroupChatTurn("A", "o", 1, 0.1m, CostReported: true);
    var unreported = new GroupChatTurn("B", "o", 1, 0m);

    Assert.True(new GroupChatResult("c", 2, 0.2m, [reported, reported]).AllCostReported);
    Assert.False(new GroupChatResult("c", 2, 0.1m, [reported, unreported]).AllCostReported);
    Assert.False(new GroupChatResult("c", 0, 0m, []).AllCostReported);
  }

  [Fact]
  public void GroupChatTurn_ValueEquality()
  {
    var a = new GroupChatTurn("AgentA", "o", 1, 0.1m);
    var b = new GroupChatTurn("AgentA", "o", 1, 0.1m);

    Assert.Equal(a, b);
  }
}
