using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Approval;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>
/// Endpoints locais do gate de aprovacao (plan.md sec.12.4). Servem os hooks das CLIs (POST /tool,
/// que cria e AGUARDA a decisao) e a UI (decidir, listar pendentes, consultar). Protegidos pelo header
/// <c>X-Approval-Token</c> (segredo por sessao); recomenda-se bind em localhost no deployment.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("internal/approvals")]
public class ApprovalsController : ControllerBase
{
  private const string TokenHeader = "X-Approval-Token";

  private readonly IApprovalService _approvalService;
  private readonly ApprovalOptions _options;

  public ApprovalsController(IApprovalService approvalService, IOptions<ApprovalOptions> options)
  {
    _approvalService = approvalService;
    _options = options.Value;
  }

  [HttpPost("tool")]
  public async Task<ActionResult<ApprovalDecisionDto>> RequestTool(
    [FromBody] ToolApprovalRequestDto body,
    CancellationToken ct)
  {
    if (!IsTokenValid())
      return Unauthorized();

    var request = new ApprovalRequest(
      Guid.NewGuid(),
      EApprovalLevel.Tool,
      ParseRoute(body.Route),
      body.CliTool,
      body.WorkflowName,
      body.StepOrder,
      body.AgentName,
      body.ActivityId,
      body.ExecutionId,
      body.SessionId ?? Guid.NewGuid(),
      body.Cwd,
      body.ToolName,
      body.ToolInput,
      body.StepContext);

    var decision = await _approvalService.RequestAsync(request, ct);
    return Ok(ToDto(decision));
  }

  [HttpPost("{id:guid}/decision")]
  public async Task<IActionResult> Decide(Guid id, [FromBody] DecisionInputDto body, CancellationToken ct)
  {
    if (!IsTokenValid())
      return Unauthorized();

    if (!Enum.TryParse<EApprovalDecisionKind>(body.Decision, ignoreCase: true, out var kind))
      return BadRequest(new { error = $"Unsupported decision '{body.Decision}'. Use 'allow' or 'deny'." });

    var applied = await _approvalService.SubmitDecisionAsync(id, kind, body.Reason, body.ModifiedInput, ct);
    return applied ? Ok() : NotFound(new { error = "No pending approval for the given id." });
  }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ApprovalRequestDto>>> ListPending(CancellationToken ct)
  {
    if (!IsTokenValid())
      return Unauthorized();

    var pending = await _approvalService.ListPendingAsync(ct);
    return Ok(pending.Select(ToDto).ToList());
  }

  [HttpGet("{id:guid}")]
  public async Task<ActionResult<ApprovalRequestDto>> Get(Guid id, CancellationToken ct)
  {
    if (!IsTokenValid())
      return Unauthorized();

    var request = await _approvalService.GetAsync(id, ct);
    return request is null ? NotFound() : Ok(ToDto(request));
  }

  private bool IsTokenValid()
  {
    if (string.IsNullOrEmpty(_options.Token))
      return true;

    return Request.Headers.TryGetValue(TokenHeader, out var provided)
      && string.Equals(provided.ToString(), _options.Token, StringComparison.Ordinal);
  }

  private static EApprovalRoute ParseRoute(string? route)
    => Enum.TryParse<EApprovalRoute>(route, ignoreCase: true, out var parsed) ? parsed : EApprovalRoute.Cli;

  private static ApprovalDecisionDto ToDto(ApprovalDecision decision)
    => new(
      decision.RequestId,
      decision.Decision.ToString().ToLowerInvariant(),
      decision.Reason,
      decision.ModifiedInput,
      decision.DecidedBy.ToString().ToLowerInvariant(),
      decision.DecidedAt);

  private static ApprovalRequestDto ToDto(ApprovalRequest request)
    => new(
      request.RequestId,
      request.Level.ToString().ToLowerInvariant(),
      request.Route.ToString().ToLowerInvariant(),
      request.CliTool,
      request.WorkflowName,
      request.StepOrder,
      request.AgentName,
      request.ActivityId,
      request.ExecutionId,
      request.SessionId,
      request.Cwd,
      request.ToolName,
      request.ToolInput,
      request.StepContext);
}

/// <summary>Corpo do POST /internal/approvals/tool (hook da CLI). O requestId e gerado no servidor.</summary>
public record ToolApprovalRequestDto(
  string? Route,
  string? CliTool,
  string? WorkflowName,
  string? StepOrder,
  string? AgentName,
  Guid? ActivityId,
  Guid? ExecutionId,
  Guid? SessionId,
  string? Cwd,
  string? ToolName,
  IReadOnlyDictionary<string, object?>? ToolInput,
  string? StepContext);

/// <summary>Corpo do POST /internal/approvals/{id}/decision (UI/humano).</summary>
public record DecisionInputDto(
  string Decision,
  string? Reason,
  IReadOnlyDictionary<string, object?>? ModifiedInput);

/// <summary>Decisao devolvida ao chamador (decision/decidedBy em minusculo).</summary>
public record ApprovalDecisionDto(
  Guid RequestId,
  string Decision,
  string? Reason,
  IReadOnlyDictionary<string, object?>? ModifiedInput,
  string DecidedBy,
  DateTime DecidedAt);

/// <summary>Solicitacao devolvida a UI (level/route em minusculo).</summary>
public record ApprovalRequestDto(
  Guid RequestId,
  string Level,
  string Route,
  string? CliTool,
  string? WorkflowName,
  string? StepOrder,
  string? AgentName,
  Guid? ActivityId,
  Guid? ExecutionId,
  Guid SessionId,
  string? Cwd,
  string? ToolName,
  IReadOnlyDictionary<string, object?>? ToolInput,
  string? StepContext);
