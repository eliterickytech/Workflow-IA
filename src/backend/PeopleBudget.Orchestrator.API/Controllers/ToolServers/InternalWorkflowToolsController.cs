using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.API.Controllers.ToolServers;

/// <summary>Tool server INTERNO da workflow-api, consumido por clientes MCP locais
/// (config aponta http://localhost:6678). <c>[AllowAnonymous]</c> e deliberado —
/// nao ha usuario no processo chamador — e o acesso e cercado pelo
/// <see cref="LocalhostOnlyAttribute"/> (RIC-188): fora do loopback, 403.</summary>
[AllowAnonymous]
[LocalhostOnly]
[ApiController]
[Route("api/toolservers/workflow-api")]
public class InternalWorkflowToolsController : ControllerBase
{
  private static readonly string[] ToolNames = ["workflow_api"];
  private readonly IMediator _mediator;

  public InternalWorkflowToolsController(IMediator mediator)
  {
    _mediator = mediator;
  }

  [HttpGet("tools")]
  public ActionResult<IReadOnlyList<string>> ListTools() => Ok(ToolNames);

  [HttpPost("tools/workflow_api")]
  public async Task<IActionResult> Invoke([FromBody] WorkflowApiToolRequest request)
  {
    var operation = request.Operation?.Trim().ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(operation))
      return BadRequest(new { error = "Operation is required." });

    return operation switch
    {
      "start_tracking" => Ok(await StartTrackingAsync(request)),
      "record_step" => Ok(await RecordStepAsync(request)),
      "approve_step" => Ok(await ApproveStepAsync(request)),
      "complete_execution" => Ok(await CompleteAsync(request)),
      "fail_execution" => Ok(await FailAsync(request)),
      "get_execution" => Ok(await GetExecutionAsync(request)),
      "list_executions" => Ok(await ListExecutionsAsync(request)),
      _ => BadRequest(new { error = $"Unsupported workflow_api operation '{request.Operation}'." })
    };
  }

  private Task<object> StartTrackingAsync(WorkflowApiToolRequest request)
  {
    return Task.FromResult<object>(new
    {
      Sprint = request.Sprint ?? throw new InvalidOperationException("Sprint is required."),
      Activity = request.Activity ?? throw new InvalidOperationException("Activity is required."),
      Context = request.Context ?? "pending",
      Projects = request.Projects ?? new List<string>(),
      request.UserId,
      Status = "TrackedInRequestScope"
    });
  }

  /// <summary>
  /// Grava a etapa quando a execucao e conduzida pela CLI e ha tokens ou saida validos. Execucao
  /// do worker recusa (o MAF grava as proprias etapas) e a resposta fica so com o rastro.
  /// </summary>
  /// <param name="request">Chamada da tool.</param>
  private async Task<object> RecordStepAsync(WorkflowApiToolRequest request)
  {
    var executionId = request.ExecutionId ?? throw new InvalidOperationException("ExecutionId is required.");
    var agentName = request.AgentName ?? throw new InvalidOperationException("AgentName is required.");
    var stepOrder = request.StepOrder ?? throw new InvalidOperationException("StepOrder is required.");
    var tokensUsed = request.TokensUsed ?? 0;
    var costUsd = request.CostUsd ?? 0;
    var output = request.Output ?? string.Empty;

    var status = "RecordedInRequestScope";
    var command = UpsertExternalStepRunCommand.FromRecordStep(
      executionId, agentName, stepOrder, tokensUsed, costUsd, output);
    if (command is not null)
    {
      try
      {
        await _mediator.Send(command);
        status = UpsertExternalStepRunCommand.RecordedStatus;
      }
      catch (ExternalStepRunRejectedException)
      {
      }
    }

    return new
    {
      executionId,
      AgentName = agentName,
      StepOrder = stepOrder,
      TokensUsed = tokensUsed,
      CostUsd = costUsd,
      Output = output,
      request.AgentId,
      Status = status
    };
  }

  private async Task<ExecutionDto> ApproveStepAsync(WorkflowApiToolRequest request)
  {
    var executionId = request.ExecutionId ?? throw new InvalidOperationException("ExecutionId is required.");
    var stepOrder = request.StepOrder ?? throw new InvalidOperationException("StepOrder is required.");
    var approved = request.Approved ?? throw new InvalidOperationException("Approved is required.");

    return await _mediator.Send(new ApproveExecutionStepCommand(
      executionId,
      stepOrder,
      approved,
      request.Feedback));
  }

  private Task<object> CompleteAsync(WorkflowApiToolRequest request)
  {
    var executionId = request.ExecutionId ?? throw new InvalidOperationException("ExecutionId is required.");
    return Task.FromResult<object>(new { ExecutionId = executionId, Status = "CompletedInRequestScope" });
  }

  private Task<object> FailAsync(WorkflowApiToolRequest request)
  {
    var executionId = request.ExecutionId ?? throw new InvalidOperationException("ExecutionId is required.");
    return Task.FromResult<object>(new
    {
      ExecutionId = executionId,
      Reason = request.Reason ?? "Execution failed by workflow_api tool.",
      Status = "FailedInRequestScope"
    });
  }

  private async Task<ExecutionDto> GetExecutionAsync(WorkflowApiToolRequest request)
  {
    var executionId = request.ExecutionId ?? throw new InvalidOperationException("ExecutionId is required.");
    return await _mediator.Send(new GetExecutionQuery(executionId));
  }

  private Task<object> ListExecutionsAsync(WorkflowApiToolRequest request)
  {
    EExecutionStatus? status = null;
    if (!string.IsNullOrWhiteSpace(request.Status) &&
        Enum.TryParse<EExecutionStatus>(request.Status, true, out var parsedStatus))
    {
      status = parsedStatus;
    }

    return Task.FromResult<object>(new
    {
      request.From,
      request.To,
      request.WorkflowId,
      Status = status?.ToString(),
      request.Project,
      request.Sprint,
      request.Activity,
      request.AgentFilter,
      Message = "List execution search is not exposed as an application query in this recovery slice."
    });
  }
}

public record WorkflowApiToolRequest(
  string Operation,
  string? ExecutionId = null,
  string? Sprint = null,
  string? Activity = null,
  string? Context = null,
  List<string>? Projects = null,
  string? UserId = null,
  string? AgentName = null,
  string? AgentId = null,
  int? StepOrder = null,
  int? TokensUsed = null,
  decimal? CostUsd = null,
  string? Output = null,
  bool? Approved = null,
  string? Feedback = null,
  string? Reason = null,
  DateTime? From = null,
  DateTime? To = null,
  Guid? WorkflowId = null,
  string? Status = null,
  string? Project = null,
  string? AgentFilter = null);
