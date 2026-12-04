using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

/// <summary>
/// Contexto de uma tentativa de execucao de step.
/// <see cref="ContractReinforcement"/> vem preenchido quando a tentativa
/// anterior violou o contrato de campos: repetir a instrucao sem dizer o que
/// falhou tende a reproduzir o mesmo erro.
/// <see cref="IterationFeedback"/> vem preenchido quando o step foi alcancado
/// por uma aresta de retorno de loop (ou de falha): e o que o verificador
/// apontou, e precisa chegar ao prompt para a reexecucao produzir saida
/// diferente.
/// </summary>
public sealed record WorkflowStepExecutionContext(
  Domain.Aggregates.Workflow.WorkflowExecution Execution,
  Agent Agent,
  Domain.Aggregates.Workflow.Workflow Workflow,
  Domain.Aggregates.Workflow.WorkflowStep Step,
  string Activity,
  string ActivityContext,
  List<string> Projects,
  string? PreviousOutput,
  ResolvedLlmConfig LlmConfig,
  User? User,
  string? ContractReinforcement = null,
  string? IterationFeedback = null,
  /// <summary>Reporta o inicio de cada turno de uma etapa de mesa redonda (RIC-227).
  /// Sem isso a etapa some da tela por mais de uma hora, sem sinal de avanco.</summary>
  Func<GroupChatTurnProgress, CancellationToken, Task>? OnGroupChatTurnStarted = null,
  /// <summary>Reporta o fim de cada turno da mesa redonda, com a saida do participante.</summary>
  Func<GroupChatTurnProgress, CancellationToken, Task>? OnGroupChatTurnCompleted = null,
  /// <summary>Arquivo onde a entrega do passo ANTERIOR ja esta gravada (RIC-227, Frente 14).
  /// Preenchido, o prompt referencia o caminho em vez de recopiar o texto inteiro.</summary>
  string? PreviousStepArtifactPath = null,
  Func<Domain.Aggregates.Workflow.ExecutionWorkspaceInfo, CancellationToken, Task>? OnWorkspaceResolved = null);
