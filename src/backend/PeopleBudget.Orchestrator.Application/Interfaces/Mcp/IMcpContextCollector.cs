using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>
/// Estagio de coleta de contexto MCP do prompt (RIC-61 I4): anuncia as tools
/// MCP das skills do agente e auto-invoca as read-only para injetar contexto
/// ANTES da execucao do agente. Extraido do PromptBuilder — e um estagio de
/// contexto, nao um canal de tools (tools de agente vivem no AgentMcpToolCatalog).
/// </summary>
public interface IMcpContextCollector
{
  Task<CollectedMcpContext> CollectAsync(
    Agent agent,
    WorkflowStep step,
    string activity,
    string activityContext,
    List<string> projects,
    ExecutionWorkspaceInfo? workspace,
    User? user,
    CancellationToken ct = default);
}
