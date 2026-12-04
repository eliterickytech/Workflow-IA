using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class StartWorkflowExecutionCommandHandler
  : IRequestHandler<StartWorkflowExecutionCommand, ExecutionDto>
{
  private readonly IWorkflowExecutor _executor;
  private readonly ILlmProviderReadinessService _readiness;

  public StartWorkflowExecutionCommandHandler(
    IWorkflowExecutor executor,
    ILlmProviderReadinessService readiness)
  {
    _executor = executor;
    _readiness = readiness;
  }

  /// <summary>
  /// Workflow assumido quando a requisicao nao diz qual usar — o caso do chat de
  /// desenvolvimento, que nao passa por tela de selecao.
  ///
  /// <para>Vive AQUI, junto do unico ponto que o consome, e nao numa pasta de "defaults":
  /// solto, o valor parecia configuracao do sistema e convidava outros pontos a assumir o
  /// mesmo padrao sem dizer por que.</para>
  ///
  /// <para><b>E um Guid compilado que aponta para um documento do banco.</b> Se aquele
  /// workflow for removido, a execucao falha na busca — nao aqui. Trocar isto por catalogo ou
  /// configuracao por projeto continua pendente.</para>
  /// </summary>
  public const string ChatDevelopmentWorkflowId = "2e73debe-3a60-4d70-9344-7f7eb8d5c781";

  /// <summary>O mesmo valor tipado.</summary>
  private static WorkflowId ChatDevelopmentWorkflow => WorkflowId.FromString(ChatDevelopmentWorkflowId);

  public async Task<ExecutionDto> Handle(
    StartWorkflowExecutionCommand command, CancellationToken ct)
  {
    var workflowId = string.IsNullOrWhiteSpace(command.Request.WorkflowId)
      ? ChatDevelopmentWorkflow
      : WorkflowId.FromString(command.Request.WorkflowId);
    var userId = !string.IsNullOrWhiteSpace(command.Request.UserId)
      ? UserId.FromString(command.Request.UserId)
      : null;

    Guid? llmProviderId = Guid.TryParse(command.Request.LlmProviderId, out var providerId)
      ? providerId
      : null;

    if (llmProviderId is Guid chosenProvider)
      await _readiness.EnsureUsableAsync(new AiProviderId(chosenProvider), ct, command.Request.ExecutionRouteMode);

    var execution = await _executor.ExecuteAsync(
      workflowId,
      command.Request.Sprint ?? string.Empty,
      command.Request.Activity ?? string.Empty,
      command.Request.Context,
      command.Request.Projects ?? new List<string>(),
      userId,
      llmProviderOverrideId: llmProviderId,
      executionRouteMode: command.Request.ExecutionRouteMode,
      ct: ct);

    return execution.ToDto();
  }
}

