using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;

/// <summary>
/// Composer MAF-native, transporte-agnostico (RIC-61 I6): produz o contexto do
/// agente como tipos M.E.AI nativos — instructions (system) + mensagens
/// (ChatMessage) — em vez de duas strings achatadas. O renderer decide o
/// formato por transporte: a rota CLI textualiza (CliPromptRenderer), a rota
/// API envia o schema nativo. Tools de agente (AITool) seguem no
/// IAgentToolProvider e entram SEMPRE em ChatOptions.Tools no switch do I7.
/// </summary>
public interface IMafAgentComposer
{
  Task<ComposedAgentContext> ComposeAsync(
    Agent agent,
    WorkflowAggregate workflow,
    WorkflowStep step,
    string activity,
    string activityContext,
    string sprint,
    List<string> projects,
    string? previousStepOutput,
    ExecutionWorkspaceInfo? workspace = null,
    CancellationToken ct = default,
    User? user = null,
    string? contractReinforcement = null,
    string? iterationFeedback = null,
    decimal? estimate = null,
    string? previousStepArtifactPath = null,
    /// <summary>O refinamento desta atividade ja existe e e aderente, entao o step valida em
    /// vez de reescrever (RIC-233). Muda a FORMA do prompt e suprime o `OUTPUT FORMAT` — sem
    /// gabarito, o agente nao produz o documento que ja esta pronto.</summary>
    bool refinementAllowsShortPath = false,
    Application.Models.Execution.ActivityArtifacts? artifacts = null,
    /// <summary>Projeto da execucao (RIC-281): recorta as skills do prompt as que o projeto
    /// enxerga e aponta o procedimento para <c>.ai/&lt;slug&gt;/skills/</c>. Nulo = sem recorte.</summary>
    Guid? executionProjectId = null);
}

/// <summary>
/// Resultado da composicao: instructions de system (identidade + instructions
/// + skills do agente), uma ChatMessage de user por secao de contexto (na
/// mesma ordem do PromptBuilder), estimativa de tokens e a trilha das
/// invocacoes MCP do estagio de coleta de contexto.
/// </summary>
public record ComposedAgentContext(
  string Instructions,
  IReadOnlyList<ChatMessage> Messages,
  int EstimatedTokens,
  IReadOnlyCollection<MCPToolResult> ContextInvocations);
