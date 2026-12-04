using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

public sealed class ProvidedAgentTools
{
  private readonly List<MCPToolResult> _invocations = new();

  public ProvidedAgentTools(IReadOnlyList<AITool>? tools = null)
  {
    Tools = tools ?? Array.Empty<AITool>();
  }

  public IReadOnlyList<AITool> Tools { get; private set; }
  public IReadOnlyCollection<MCPToolResult> Invocations => _invocations.AsReadOnly();

  public void SetTools(IReadOnlyList<AITool> tools)
  {
    Tools = tools;
  }

  public void Record(MCPToolResult result)
  {
    _invocations.Add(result);
  }
}
