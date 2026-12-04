using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

public interface IMCPClient
{
  Task<MCPToolResult> InvokeToolAsync(
    string toolName,
    Dictionary<string, object> parameters,
    CancellationToken ct = default,
    MCPInvocationContext? context = null);
}
