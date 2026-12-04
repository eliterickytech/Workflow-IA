using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp.Models;

public class ProvidedAgentToolsTests
{
  private static AITool NoopTool()
  {
    Func<string> handler = () => "x";
    return AIFunctionFactory.Create(handler, "noop", "desc");
  }

  [Fact]
  public void DefaultConstructor_HasEmptyToolsAndInvocations()
  {
    var provided = new ProvidedAgentTools();

    Assert.Empty(provided.Tools);
    Assert.Empty(provided.Invocations);
  }

  [Fact]
  public void Constructor_WithNull_UsesEmptyTools()
  {
    var provided = new ProvidedAgentTools(null);

    Assert.Empty(provided.Tools);
  }

  [Fact]
  public void Constructor_WithTools_ExposesThem()
  {
    var tool = NoopTool();

    var provided = new ProvidedAgentTools(new[] { tool });

    Assert.Same(tool, Assert.Single(provided.Tools));
  }

  [Fact]
  public void SetTools_ReplacesTools()
  {
    var provided = new ProvidedAgentTools();
    var tool = NoopTool();

    provided.SetTools(new[] { tool });

    Assert.Same(tool, Assert.Single(provided.Tools));
  }

  [Fact]
  public void Record_AppendsInvocationsInOrder()
  {
    var provided = new ProvidedAgentTools();
    var first = new MCPToolResult(true, "one");
    var second = new MCPToolResult(false, "two", Error: "boom");

    provided.Record(first);
    provided.Record(second);

    Assert.Equal(2, provided.Invocations.Count);
    Assert.Same(first, provided.Invocations.First());
    Assert.Same(second, provided.Invocations.Last());
  }
}
