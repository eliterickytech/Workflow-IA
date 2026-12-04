using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>Secao textual pronta do prompt (MCP TOOLS AVAILABLE / MCP COLLECTED
/// CONTEXT) + trilha das invocacoes auto-executadas na coleta.</summary>
public record CollectedMcpContext(
  string Section,
  IReadOnlyCollection<MCPToolResult> Invocations);
