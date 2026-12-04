using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <param name="Skill">Skill que trouxe a tool; nula quando a tool foi atribuida direto ao agente.</param>
public sealed record ResolvedAgentMcpTool(
  Skill? Skill,
  string FunctionName,
  string RequestedToolName,
  string ServerName,
  string Description);
