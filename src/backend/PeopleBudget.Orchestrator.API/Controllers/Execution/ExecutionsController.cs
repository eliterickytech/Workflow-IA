using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ExecutionsController : ControllerBase
{
  private readonly IMediator _mediator;

  public ExecutionsController(IMediator mediator) => _mediator = mediator;

  /// <summary>Ator (usuario autenticado) para os eventos de audit do tracking.</summary>
  private (string? UserId, string? Email) CurrentActor()
  {
    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? User.FindFirstValue("sub");
    var email = User.FindFirstValue(ClaimTypes.Email)
                ?? User.FindFirstValue("email");
    return (userId, email);
  }

  /// <summary>
  /// POST /api/executions
  /// Dois modos:
  ///   - Tracking-only (driven pelo hook Python): payload contem `issue` + `workflow`.
  ///     Cria um WorkflowExecution sem invocar o MAF orchestrator.
  ///   - MAF (driven pelo runtime .NET): payload contem `sprint` + `activity` + `workflowId`.
  ///     Dispara IWorkflowExecutor.ExecuteAsync.
  /// </summary>
  [HttpPost]
  public async Task<ActionResult<ExecutionDto>> Start(
    [FromBody] StartExecutionRequest request,
    CancellationToken ct)
  {
    if (!string.IsNullOrWhiteSpace(request.ActivityId))
    {
      if (!Guid.TryParse(request.ActivityId, out var actGuid))
        return BadRequest(new { message = "ActivityId invalido (Guid esperado)." });

      var (actorId, actorEmail) = CurrentActor();
      try
      {
        var trackingResult = await _mediator.Send(new RegisterExecutionTrackingCommand(
          actGuid,
          request.StartedAt,
          actorId,
          actorEmail), ct);
        return CreatedAtAction(nameof(GetById), new { id = trackingResult.Id }, trackingResult);
      }
      catch (ActivityNotFoundException ex) { return NotFound(new { message = ex.Message }); }
      catch (UserNotAuthorizedForProjectException ex)
      {
        return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
      }
    }

    var result = await _mediator.Send(new StartWorkflowExecutionCommand(request), ct);
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  /// <summary>
  /// GET /api/executions
  /// Lista execucoes com filtros opcionais (status, workflow, issue, janela) e paginacao.
  /// Alimenta a tabela "ao vivo" e listagens do Portal Admin.
  /// </summary>
  [HttpGet]
  public async Task<ActionResult<PagedResult<ExecutionSummaryDto>>> List(
    [FromQuery] string? status,
    [FromQuery] string? workflow,
    [FromQuery] string? issue,
    [FromQuery] string? activityId,
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    [FromQuery] string? projectId = null,
    CancellationToken ct = default)
  {
    Guid? activityGuid = null;
    if (!string.IsNullOrWhiteSpace(activityId) && Guid.TryParse(activityId, out var ag))
      activityGuid = ag;

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;

    var result = await _mediator.Send(
      new ListExecutionsQuery(status, workflow, issue, from, to, page, pageSize, User.ScopeUserId(), activityGuid, projectGuid), ct);
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<ExecutionDto>> GetById(string id, CancellationToken ct)
  {
    try
    {
      var result = await _mediator.Send(new GetExecutionQuery(id), ct);
      return Ok(result);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
      when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
    {
      return NotFound(new { message = ex.Message });
    }
  }

  /// <summary>
  /// PATCH /api/executions/{id}/project
  /// Atualiza o projeto pai (ProjectId+ProjectName) por nome.
  /// Hook envia `--project-name "HR-PEOPLEBUDGET"`; handler resolve para Guid.
  /// </summary>
  [HttpPatch("{id}/project")]
  public async Task<ActionResult<ExecutionDto>> SetProject(
    string id,
    [FromBody] SetExecutionProjectRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    try
    {
      var dto = await _mediator.Send(
        new SetExecutionProjectCommand(execId, request.ProjectName), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPost("{id}/hook-events")]
  public async Task<ActionResult<ExecutionDto>> RecordHookEvent(
    string id,
    [FromBody] RecordHookEventRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    try
    {
      var (actorId, actorEmail) = CurrentActor();
      var dto = await _mediator.Send(
        new RecordHookEventCommand(execId, request.HookName, request.Status,
          request.Output, request.Error, request.StartedAt, request.CompletedAt,
          actorId, actorEmail), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>
  /// PUT /api/executions/{id}/step-runs — grava o acumulado de uma etapa conduzida pela CLI
  /// externa (sessao do harness): tokens, voltas e ferramentas lidos do transcript pelo hook
  /// <c>usage_tracker</c>. Idempotente: o hook reenvia sempre o total acumulado.
  /// 409 quando a execucao e do worker (o MAF grava as proprias etapas) ou ja terminou.
  /// </summary>
  [HttpPut("{id}/step-runs")]
  public async Task<ActionResult<ExecutionDto>> UpsertExternalStepRun(
    string id,
    [FromBody] UpsertExternalStepRunRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    try
    {
      var (actorId, actorEmail) = CurrentActor();
      var dto = await _mediator.Send(new UpsertExternalStepRunCommand(
        execId, request.AgentName, request.StepOrder, request.TurnIndex,
        request.StartedAt, request.EndedAt, request.TokensUsed, request.CostUsd,
        request.Turns, request.ApiDurationMs, request.OutputSummary, request.ExecutionMode,
        actorId, actorEmail,
        new PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.StepRunUsageDetail(
          request.InputTokens, request.OutputTokens, request.CacheReadTokens, request.CacheWriteTokens,
          request.UsageSource, Estimated: false, NotMeasured: request.TokensNotMeasured)), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
    catch (ExternalStepRunRejectedException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>
  /// PATCH /api/executions/{id}/steps/{stepRunId}/sub-project
  /// Correcao manual via Portal Admin: atribui (ou limpa) o sub-projeto
  /// de um stepRun ja registrado quando o agente esqueceu o tag.
  /// Body: { "subProjectName": "Worker-Products" } ou { "subProjectName": null }.
  /// </summary>
  [HttpPatch("{id}/steps/{stepRunId}/sub-project")]
  public async Task<ActionResult<ExecutionDto>> SetStepRunSubProject(
    string id,
    string stepRunId,
    [FromBody] SetStepRunSubProjectRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    if (!Guid.TryParse(stepRunId, out var srId))
      return BadRequest(new { message = "Invalid stepRun id." });

    try
    {
      var dto = await _mediator.Send(new SetStepRunSubProjectCommand(
        execId, srId, request.SubProjectName), ct);
      return Ok(dto);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return NotFound(new { message = ex.Message });
    }
    catch (InvalidOperationException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  [HttpPut("{id}/complete")]
  public async Task<ActionResult<ExecutionDto>> Complete(
    string id,
    [FromBody] CompleteExecutionRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    try
    {
      var (actorId, actorEmail) = CurrentActor();
      var dto = await _mediator.Send(new CompleteExecutionCommand(
        execId, request.EndedAt, request.FinalVerdict, actorId, actorEmail, request.ForceClose), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }


  /// <summary>
  /// POST /api/executions/{id}/cancel — pede a PARADA de uma execucao em andamento
  /// (RIC-227, Frente 6).
  ///
  /// <para>O cancelamento e cooperativo: marca a decisao e quem executa percebe no proprio
  /// ciclo de posse e para. Antes disto nao havia como parar — o unico caminho era editar o
  /// banco na mao, e o worker sobrescrevia o status ao encerrar.</para>
  /// </summary>
  [HttpPost("{id}/cancel")]
  public async Task<ActionResult<ExecutionDto>> Cancel(
    string id,
    [FromBody] CancelExecutionRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });

    try
    {
      var (actorId, actorEmail) = CurrentActor();
      var reason = string.IsNullOrWhiteSpace(request?.Reason)
        ? "Cancelada pelo operador."
        : request!.Reason!;

      var dto = await _mediator.Send(new CancelExecutionCommand(execId, reason, actorId, actorEmail), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>GET /api/executions/{id}/gates — lista todos os gates da execucao.</summary>
  [HttpGet("{id}/gates")]
  public async Task<ActionResult<IReadOnlyList<ExecutionGateDto>>> ListGates(string id, CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId)) return BadRequest(new { message = "Invalid execution id." });
    var result = await _mediator.Send(
      new PeopleBudget.Orchestrator.Application.Queries.Executions.Gates.ListGatesByExecutionQuery(execId), ct);
    return Ok(result);
  }

  /// <summary>POST /api/executions/{id}/gates — hook do workflow cria gate Pending
  /// e fica em polling do verdict. Body: {gateName, details}.</summary>
  [HttpPost("{id}/gates")]
  public async Task<ActionResult<ExecutionGateDto>> RequestGate(
    string id,
    [FromBody] RequestExecutionGateRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId)) return BadRequest(new { message = "Invalid execution id." });
    if (string.IsNullOrWhiteSpace(request.GateName))
      return BadRequest(new { message = "gateName obrigatorio." });

    var (actorId, _) = CurrentActor();
    try
    {
      var dto = await _mediator.Send(new PeopleBudget.Orchestrator.Application.Commands.Executions.Gates
        .RequestExecutionGateCommand(execId, request.GateName, request.Details, actorId), ct);
      return CreatedAtAction(nameof(ListGates), new { id }, dto);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return NotFound(new { message = ex.Message });
    }
  }

  /// <summary>GET /api/executions/{id}/gates/{gateId} — polling endpoint do hook.</summary>
  [HttpGet("{id}/gates/{gateId}")]
  public async Task<ActionResult<ExecutionGateDto>> GetGate(string id, string gateId, CancellationToken ct)
  {
    if (!Guid.TryParse(gateId, out var gid)) return BadRequest(new { message = "Invalid gate id." });
    var dto = await _mediator.Send(
      new PeopleBudget.Orchestrator.Application.Queries.Executions.Gates.GetGateByIdQuery(gid), ct);
    if (dto == null) return NotFound();
    return Ok(dto);
  }

  /// <summary>POST /api/executions/{id}/gates/{gateId}/decide — operador decide
  /// o gate via Portal. Body: {verdict, comment}.</summary>
  [HttpPost("{id}/gates/{gateId}/decide")]
  public async Task<ActionResult<ExecutionGateDto>> DecideGate(
    string id,
    string gateId,
    [FromBody] DecideExecutionGateRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(gateId, out var gid)) return BadRequest(new { message = "Invalid gate id." });
    if (string.IsNullOrWhiteSpace(request.Verdict))
      return BadRequest(new { message = "verdict obrigatorio." });

    var (actorId, _) = CurrentActor();
    if (string.IsNullOrWhiteSpace(actorId) || !Guid.TryParse(actorId, out var decidedBy))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });

    try
    {
      var dto = await _mediator.Send(new PeopleBudget.Orchestrator.Application.Commands.Executions.Gates
        .DecideExecutionGateCommand(gid, request.Verdict, request.Comment, decidedBy, request.ApprovedCriterionIds), ct);
      return Ok(dto);
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return NotFound(new { message = ex.Message });
    }
  }

  [HttpPut("{id}/fail")]
  public async Task<ActionResult<ExecutionDto>> Fail(
    string id,
    [FromBody] FailExecutionRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var execId))
      return BadRequest(new { message = "Invalid execution id." });
    try
    {
      var (actorId, actorEmail) = CurrentActor();
      var dto = await _mediator.Send(new FailExecutionCommand(
        execId, request.Reason, request.EndedAt, request.FinalVerdict, actorId, actorEmail), ct);
      return Ok(dto);
    }
    catch (ExecutionNotFoundException ex) { return NotFound(new { message = ex.Message }); }
  }

  /// <summary>POST /api/executions/{id}/approve-step — operador aprova ou rejeita
  /// a execucao parada em AwaitingApproval. Approved=true transita pra Running
  /// e dispara ResumeAsync (workflow segue do ultimo step). Approved=false
  /// chama Reject() com feedback obrigatorio.</summary>
  [HttpPost("{id}/approve-step")]
  public async Task<ActionResult<ExecutionDto>> ApproveStep(
    string id,
    [FromBody] ApproveExecutionStepRequest request,
    CancellationToken ct)
  {
    if (!Guid.TryParse(id, out _))
      return BadRequest(new { message = "Invalid execution id." });
    if (!request.Approved && string.IsNullOrWhiteSpace(request.Feedback))
      return BadRequest(new { message = "Feedback obrigatorio quando Approved=false." });

    try
    {
      var stepOrder = request.StepOrder is { } raw
        ? StepOrderInput.Decompose(raw).StepOrder
        : (int?)null;
      var dto = await _mediator.Send(new ApproveExecutionStepCommand(
        id, stepOrder, request.Approved, request.Feedback), ct);
      return Ok(dto);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }
}
