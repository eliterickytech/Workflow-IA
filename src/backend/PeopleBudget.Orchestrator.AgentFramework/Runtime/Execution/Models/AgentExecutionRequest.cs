using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

public record AgentExecutionRequest(
  Agent Agent,
  string Activity,
  string ActivityContext,
  IReadOnlyList<string> Projects,
  WorkflowAggregate Workflow,
  WorkflowStepAggregate Step,
  ComposedPromptContext Composed,
  ResolvedLlmConfig LlmConfig,
  ExecutionWorkspaceInfoAggregate? Workspace,
  UserId? UserId = null,
  Guid? ExecutionId = null,
  IReadOnlyCollection<string>? AllowedTools = null,
  IReadOnlyCollection<string>? AllowedServers = null,
  Guid? ActivityId = null,
  string? RouteModeOverride = null,
  /// <summary>Quanto ainda cabe do orcamento da execucao, em dolares (RIC-257). Vira teto da
  /// invocacao na CLI: a guarda entre steps confere o acumulado ANTES de chamar o agente, entao
  /// sem este limite um step que comeca dentro do teto pode estoura-lo sozinho. Null quando nao
  /// ha teto configurado.</summary>
  decimal? RemainingBudgetUsd = null,
  /// <summary>Turno dentro de uma mesa redonda, quando a etapa e colaborativa. Null nas etapas
  /// comuns. Usado pelo escopo de sessao <c>turn</c> para dar conversa propria a cada
  /// participante.</summary>
  int? TurnIndex = null,
  /// <summary>Projeto da execucao. Decide quais servidores e tools MCP o agente recebe; nulo
  /// deixa so os itens universais.</summary>
  Guid? ProjectId = null,
  /// <summary>0 no agente do passo; 1 quando ele foi chamado como subagente por outro agente
  /// (ver <c>SubAgentInvoker</c>). Subagente nao recebe subagentes.</summary>
  int SubAgentDepth = 0,
  Guid? MongoReviewRunId = null,
  AiProviderId? LlmProviderOverrideId = null);
