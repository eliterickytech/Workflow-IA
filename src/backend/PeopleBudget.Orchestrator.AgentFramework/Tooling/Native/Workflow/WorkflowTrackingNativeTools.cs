using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Common;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;

public class WorkflowTrackingNativeTools : NativeToolSetBase
{
  private readonly IMediator _mediator;
  private readonly AgentExecutionRequest _request;

  public WorkflowTrackingNativeTools(
    IMediator mediator,
    AgentExecutionRequest request,
    ProvidedAgentTools sink)
    : base(sink)
  {
    _mediator = mediator;
    _request = request;
  }

  public Task<string> StartTrackingAsync(
    string sprint,
    string activity,
    string? context = null,
    string? projects = null,
    string? userId = null,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_start_tracking",
      "write",
      () => Task.FromResult<object>(new
      {
        ExecutionId = _request.ExecutionId,
        Sprint = sprint,
        Activity = activity,
        Context = string.IsNullOrWhiteSpace(context) ? _request.ActivityContext : context,
        Projects = ParseProjects(projects),
        UserId = string.IsNullOrWhiteSpace(userId) ? _request.UserId?.Value.ToString() : userId,
        Status = "TrackedInCurrentExecution"
      }));
  }

  public Task<string> RecordStepAsync(
    string executionId,
    string agentName,
    int stepOrder,
    string output,
    int tokensUsed = 0,
    decimal costUsd = 0,
    string? agentId = null,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_record_step",
      "write",
      async () => (object)new
      {
        ExecutionId = executionId,
        AgentName = agentName,
        AgentId = agentId,
        StepOrder = stepOrder,
        TokensUsed = tokensUsed,
        CostUsd = costUsd,
        Output = output,
        Status = await TryRecordStepAsync(executionId, agentName, stepOrder, tokensUsed, costUsd, output, ct)
      });
  }

  /// <summary>
  /// Grava a etapa quando a execucao e conduzida pela CLI e ha tokens ou saida validos. Na
  /// execucao do worker o MAF ja grava a etapa, a gravacao e recusada e fica so o rastro.
  /// </summary>
  /// <returns>Status devolvido pela tool.</returns>
  private async Task<string> TryRecordStepAsync(
    string executionId, string agentName, int stepOrder, int tokensUsed, decimal costUsd, string output,
    CancellationToken ct)
  {
    var command = UpsertExternalStepRunCommand.FromRecordStep(
      executionId, agentName, stepOrder, tokensUsed, costUsd, output,
      _request.UserId?.Value.ToString());
    if (command is null) return "RecordedInAgentTrace";

    try
    {
      await _mediator.Send(command, ct);
      return UpsertExternalStepRunCommand.RecordedStatus;
    }
    catch (ExternalStepRunRejectedException)
    {
      return "RecordedInAgentTrace";
    }
  }

  public Task<string> ApproveStepAsync(
    string executionId,
    int stepOrder,
    bool approved,
    string? feedback = null,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_approve_step",
      "write",
      async () => await _mediator.Send(
        new ApproveExecutionStepCommand(
          executionId,
          stepOrder,
          approved,
          feedback),
        ct));
  }

  public Task<string> CompleteExecutionAsync(
    string executionId,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_complete_execution",
      "write",
      () => Task.FromResult<object>(new
      {
        ExecutionId = executionId,
        Status = "CompletedInAgentTrace"
      }));
  }

  public Task<string> FailExecutionAsync(
    string executionId,
    string reason,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_fail_execution",
      "write",
      () => Task.FromResult<object>(new
      {
        ExecutionId = executionId,
        Status = "FailedInAgentTrace",
        Reason = reason
      }));
  }

  public Task<string> GetExecutionAsync(
    string executionId,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_get_execution",
      "read",
      async () => await _mediator.Send(new GetExecutionQuery(executionId), ct));
  }

  public Task<string> ListExecutionsAsync(
    string? sprint = null,
    string? activity = null,
    string? project = null,
    string? agentName = null,
    string? status = null,
    string? workflowId = null,
    string? fromIso = null,
    string? toIso = null,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "workflow_api_list_executions",
      "read",
      () => Task.FromResult<object>(new
      {
        From = ParseDate(fromIso),
        To = ParseDate(toIso),
        WorkflowId = ParseGuid(workflowId),
        Status = ParseStatus(status),
        Project = project,
        Sprint = sprint,
        Activity = activity,
        AgentName = agentName,
        Message = "List execution search is not exposed as an application query in this recovery slice."
      }));
  }

  protected override string Serialize(object result)
  {
    return result switch
    {
      ExecutionDto execution => base.Serialize(execution),
      IReadOnlyList<ExecutionDto> executions => base.Serialize(executions),
      _ => base.Serialize(result)
    };
  }

  private List<string> ParseProjects(string? projects)
  {
    if (string.IsNullOrWhiteSpace(projects))
      return _request.Projects.ToList();

    return projects
      .Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  private static DateTime? ParseDate(string? value)
  {
    return DateTime.TryParse(value, out var parsed)
      ? parsed
      : null;
  }

  private static Guid? ParseGuid(string? value)
  {
    return Guid.TryParse(value, out var parsed)
      ? parsed
      : null;
  }

  private static EExecutionStatus? ParseStatus(string? value)
  {
    return Enum.TryParse<EExecutionStatus>(value, true, out var parsed)
      ? parsed
      : null;
  }
}
